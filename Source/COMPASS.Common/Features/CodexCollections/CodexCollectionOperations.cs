using Avalonia.Platform.Storage;
using COMPASS.Common.Domain;
using COMPASS.Common.Features.Codices;
using COMPASS.Common.Features.Covers;
using COMPASS.Common.Features.ImportExport;
using COMPASS.Common.Features.Persistence.Storage;
using COMPASS.Common.Features.Tabs;
using COMPASS.Common.Features.Tags;
using COMPASS.Infra.Collections;
using COMPASS.Infra.IO;
using COMPASS.Infra.Logging;

namespace COMPASS.Common.Features.CodexCollections;

/// <summary>
/// Domain operations for <see cref="CodexCollection"/>
/// </summary>
public class CodexCollectionOperations(
    IUserFilesStorageService userFilesStorageService,
    ICoverStorageService coverStorageService,
    ICoverService coverService,
    IImportExportService importExportService,
    ILogger logger,
    Lazy<CollectionManager> collectionManager,
    CodexOperations codexOperations,
    Lazy<ImportFilesViewModelFactory> importFilesVmFactory,
    IActiveTabContext activeTabContext)
{
    /// <summary>
    /// Merges all codices & tags from the source collection into the target collection.
    /// </summary>
    /// <param name="source"></param>
    /// <param name="target"></param>
    /// <param name="separateTags">Whether to separate tags into a group named after the source collection.</param>
    public void Merge(CodexCollection source, CodexCollection target, bool separateTags = false)
    {
        if(source == target)
        {
            logger.Warn("Attempted to merge a collection into itself. Operation aborted."); 
            return;
        }

        //Deep-copy tags so source and target never share Tag instances.
        List<Tag> rootsToImport = TagOperations.DeepCloneTags(source.RootTags, out Dictionary<Tag, Tag> tagOrigToClone);
        if (separateTags)
        {
            var rootTag = new Tag
            {
                IsGroup = true,
                Name = source.Name.Trim('_')
            };
            foreach (Tag clonedRoot in rootsToImport)
            {
                clonedRoot.Parent = rootTag;
                rootTag.Children.Add(clonedRoot);
            }
            rootsToImport = [rootTag];
        }
        target.AddTags(rootsToImport);

        //merge codices (with file copies)
        CopyCodicesToTarget(source, target, tagOrigToClone);

        //merge info
        target.Info.MergeWith(source.Info);
    }

    private void CopyCodicesToTarget(CodexCollection source, CodexCollection target, Dictionary<Tag, Tag> tagMap)
    {
        bool canImportFiles = false;
        if (userFilesStorageService.HasUserFiles(source))
        {
            canImportFiles = userFilesStorageService.EnsureDirectoryExists(target);
            if (!canImportFiles)
            {
                logger.Warn("The files referenced by the import items could not be copied.");
            }
        }

        HashSet<Tag> unmappedTags = [];
        foreach (Codex codex in source.AllCodices)
        {
            var copyCodex = new Codex(target);
            copyCodex.CopyFrom(codex);
            
            //replace tags from old collection to the clone in new collection
            copyCodex.Tags.Clear();
            foreach (Tag tag in codex.Tags)
            {
                if(tagMap.TryGetValue(tag, out Tag? clone))
                {
                    copyCodex.Tags.Add(clone);
                }
                else
                {
                    unmappedTags.Add(tag);
                }
            }

            //Give it a new id that is unique to this collection
            copyCodex.Id = IdGenerator.GetAvailableId(target.AllCodices);
            copyCodex.GlobalId = Guid.NewGuid();

            //Copy thumbnail and cover
            coverStorageService.MoveCodexDataToCollection(copyCodex, target, copy: true);

            //Copy user files included in import
            if (canImportFiles)
            {
                userFilesStorageService.MoveCodexDataToCollection(copyCodex, target, source, copy: true);
            }

            target.AllCodices.Add(copyCodex);
        }

        if (unmappedTags.Count > 0)
        {
            logger.Warn($"Copied {source.AllCodices.Count} items from {source.Name} to {target.Name}, " +
                $"but {unmappedTags.Count} tags had no mapping and were dropped from the copies: " +
                $"{string.Join(", ", unmappedTags.Select(tag => tag.Name))}.");
        }
    }

    public Codex CreateNewCodex(CodexCollection collection)
    {
        var codex = new Codex(collection)
        {
            Id = IdGenerator.GetAvailableId(collection.AllCodices)
        };
        codex.CoverArtPath = coverStorageService.GetCoverPath(collection, codex);
        return codex;
    }

    public async Task<IList<Codex>> ImportFilesAsync(IList<FileSnapshot> files, string targetCollectionId)
    {
        using CollectionHandle targetCollectionHandle = collectionManager.Value.LoadCollection(targetCollectionId)
                                                        ?? throw new LoadException(targetCollectionId);
        var targetCollection = targetCollectionHandle.CollectionVM.Collection;

        //filter out codices already in collection & banned paths
        HashSet<string> existingPaths = targetCollection.AllCodices
            .Select(codex => codex.Sources.File?.RealPath)
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .RemoveNulls() //redundant with Where clause above, but makes compiler happy
            .ToHashSet();

        var sourceSets = files
            .DistinctBy(file => file.RealPath)
            .Where(file => !existingPaths.Contains(file.RealPath))
            .Where(file => !PathUtils.MatchesAnyGlob(file.RealPath, targetCollection.Info.BanishedPaths))
            .Select(file => new SourceSet()
            {
                File = file,
            })
            .ToList();

        return await CreateCodicesAsync(sourceSets, targetCollectionId);
    }

    public async Task ImportStorageItemsAsync(IList<IStorageItem> storageItems, string targetCollectionId)
    {
        using CollectionHandle targetCollectionHandle = collectionManager.Value.LoadCollection(targetCollectionId)
                                                       ?? throw new LoadException(targetCollectionId);
        var targetCollection = targetCollectionHandle.CollectionVM.Collection;

        PathClassification classifiedPaths = await importExportService.GetImportablePathsAsync(storageItems, targetCollection);

        var folders = classifiedPaths.Folders;
        List<FileSnapshot> files = classifiedPaths.Files.Select(path => new FileSnapshot(path)).ToList();

        if (folders.Count != 0)
        {
            using ImportFilesViewModel folderImportVM = importFilesVmFactory.Value.Create(autoImport: false);
            folderImportVM.RecursiveDirectories = folders;
            folderImportVM.Files = files;
            await folderImportVM.Import();
        }
        else
        {
            switch (files.Count)
            {
                case 0:
                    return;
                case 1 when files[0].Name.EndsWith(Constants.SatchelExtension):
                    if(activeTabContext.ActiveTab != null)
                        await activeTabContext.ActiveTab.ImportSatchelAsync(files[0].AccessPath);
                    break;
                default:
                    IList<Codex> importedCodices = await ImportFilesAsync(files, targetCollectionId);
                    activeTabContext.ActiveTab?.SelectCodices(importedCodices);
                    break;
            }
        }
    }

    public async Task<IList<Codex>> CreateCodicesAsync(IList<SourceSet> sourceSets, string? targetCollectionId = null)
    {
        targetCollectionId ??= activeTabContext.ActiveTab?.CollectionVM.Identifier
                               ?? throw new NoTabException("There is no open tab, so no collection to import the items to");

        using CollectionHandle targetCollectionHandle = collectionManager.Value.LoadCollection(targetCollectionId)
                                                        ?? throw new LoadException(targetCollectionId);
        var targetCollection = targetCollectionHandle.CollectionVM.Collection;

        if (sourceSets.Count == 0) return [];

        List<Codex> newCodices = [];

        //make new codices synchronously so they all have a valid ID
        foreach (SourceSet sourceSet in sourceSets)
        {
            Codex newCodex = CreateNewCodex(targetCollection);
            newCodex.Sources = sourceSet;
            newCodices.Add(newCodex);
            targetCollection.AllCodices.Add(newCodex);
        }

        targetCollection.Save();

        //now get metadata and cover async
        await codexOperations.FetchMetadata(newCodices);
        await coverService.FetchAndApplyCovers(newCodices);

        foreach (Codex codex in newCodices)
        {
            codex.NotifyCoverChanged();
        }

        return newCodices;
    }
}
