using Autofac.Features.Indexed;
using Avalonia.Platform.Storage;
using COMPASS.Common.Domain;
using COMPASS.Common.Features.Covers;
using COMPASS.Common.Features.Persistence;
using COMPASS.Common.Features.Persistence.Repositories;
using COMPASS.Common.Features.Persistence.Storage;
using COMPASS.Infra.Application;
using COMPASS.Infra.Avalonia.Files;
using COMPASS.Infra.Collections;
using COMPASS.Infra.IO;
using COMPASS.Infra.Logging;
using COMPASS.Infra.Measuring;
using COMPASS.Infra.Notifications;
using COMPASS.Infra.Progress;
using NuGet.Versioning;
using SharpCompress.Archives;
using SharpCompress.Archives.Zip;
using SharpCompress.Common;
using SharpCompress.Writers.Zip;
using System.Text.Json;
using Constants = COMPASS.Common.Domain.Constants;
using Notification = COMPASS.Infra.Notifications.Notification;
namespace COMPASS.Common.Features.ImportExport;

public class ImportExportService(
    IApplicationService applicationService,
    IApplicationDataService applicationDataService,
    ICoverStorageService coverStorageService,
    IFilesService filesService,
    IIOService ioService,
    INotificationService windowedNotificationService,
    IUserFilesStorageService userFilesStorageService,
    ILogger logger,
    ProgressTrackingManager progressTrackingManager,
    IIndex<StorageStrategy, ICodexCollectionRepository> repositories)
    : IImportExportService
{
    private const string CodicesFileName = "CodexInfo.xml";
    private const string TagsFileName = "Tags.xml";
    private const string CollectionInfoFileName = "CollectionInfo.xml";

    public FilePickerFileType SatchelExtensionFilter => field ??=
        new("COMPASS Satchel File")
        {
            Patterns = [$"*{Constants.SatchelExtension}"]
        };

    #region Import

    /// <summary>
    /// Turns storage items handed over by another app into paths that can be imported, sorted into folders and files. 
    /// Items that are not a file on disk, are saved into the collection's file folder first.
    /// </summary>
    public async Task<PathClassification> GetImportablePathsAsync(IEnumerable<IStorageItem> storageItems, CodexCollection collection)
    {
        //Distinguish between items that are a folders/files on disk and those that are not
        filesService.ClassifyDroppedFiles(storageItems, out List<string> filesOnDisk, out List<IStorageFile> filesFromStream);

        List<string> pathsToImport = [.. filesOnDisk];

        if (filesFromStream.Count != 0)
        {
            List<string> savedPaths = await userFilesStorageService.SaveStorageFiles(collection, filesFromStream);

            pathsToImport.AddRange(savedPaths);
        }

        PathClassification classifiedPaths = PathUtils.ClassifyPaths(pathsToImport);

        if (classifiedPaths.Missing.Count != 0)
        {
            logger.Warn($"Skipped {classifiedPaths.Missing.Count} item(s) that no longer exist: " +
                $"{string.Join(", ", classifiedPaths.Missing)}");
        }

        return classifiedPaths;
    }

    public async Task<CodexCollection?> OpenSatchel(string? satchelPath = null)
    {
        FilePickerOpenOptions options = new()
        {
            FileTypeFilter = [SatchelExtensionFilter],
            AllowMultiple = false,
            Title = "Choose a COMPASS Satchel file to import",
        };

        if (satchelPath == null)
        {
            //ask for satchel file using fileDialog
            var files = await filesService.OpenFilesAsync(options);

            if (!files.Any()) return null;
            using var file = files.Single();
            satchelPath = file.Path.LocalPath;
        }

        string satchelName = Path.GetFileName(satchelPath);
        string version = applicationService.Version;

        //Check compatibility
        await using (var archive = await ZipArchive.OpenAsyncArchive(satchelPath))
        {
            var satchelInfoFile = await archive.EntriesAsync.SingleOrDefaultAsync(entry => entry.Key == Constants.SatchelInfoFileName);
            if (satchelInfoFile == null)
            {
                //No version information means we cannot ensure compatibility, so abort
                string message =
                    $"Cannot import {satchelName} because it does not contain version info, and might therefor not be compatible with your version v{version}.";
                logger.Warn(message);
                Notification warnNotification = new($"Could not import {satchelName}", message, Severity.Warning);
                await windowedNotificationService.ShowDialog(warnNotification);
                return null;
            }

            //Read the file contents
            string json = string.Empty;
            using (var stream = new MemoryStream())
            {
                satchelInfoFile.WriteTo(stream);
                stream.Seek(0, SeekOrigin.Begin);
                using StreamReader reader = new(stream);
                json = await reader.ReadToEndAsync();
            }

            var satchelInfo = JsonSerializer.Deserialize<SatchelInfo>(json);
            if (satchelInfo == null)
            {
                //No version information means we cannot ensure compatibility, so abort
                string message =
                    $"Cannot import {satchelName} because it does not contain version info, and might therefor not be compatible with your version v{version}.";
                logger.Warn(message);
                Notification warnNotification = new($"Could not import {satchelName}", message, Severity.Warning);
                await windowedNotificationService.ShowDialog(warnNotification);
                return null;
            }

            SemanticVersion currentVersion = SemanticVersion.Parse(version);
            var minVersions = new List<SemanticVersion> { currentVersion }; //keep a list of min requirements

            var filesInZip = await archive.EntriesAsync.Select(entry => entry.Key).ToListAsync();

            //Check Codex version
            if (filesInZip.Contains(CodicesFileName))
            {
                SemanticVersion minCodexVersion = SemanticVersion.Parse(satchelInfo.MinCodexInfoVersion);
                minVersions.Add(minCodexVersion);
            }

            //Check tags version
            if (filesInZip.Contains(TagsFileName))
            {
                SemanticVersion minVersion = SemanticVersion.Parse(satchelInfo.MinTagsVersion);
                minVersions.Add(minVersion);
            }

            //Check collection info version
            if (filesInZip.Contains(CollectionInfoFileName))
            {
                SemanticVersion minVersion = SemanticVersion.Parse(satchelInfo.MinCollectionInfoVersion);
                minVersions.Add(minVersion);
            }

            //current version must exceed all min versions
            if (minVersions.Any() && minVersions.Max()! > currentVersion)
            {
                string message =
                    $"Cannot import {Path.GetFileName(satchelPath)} because it was created in a newer version of COMPASS (v{satchelInfo.CreationVersion}), " +
                    $"and has indicated to be incompatible with your version v{version}. Please update and try again.";
                logger.Warn(message);
                Notification warnNotification = new($"Could not import {Path.GetFileName(satchelPath)}", message,
                    Severity.Warning);
                await windowedNotificationService.ShowDialog(warnNotification);
                return null;
            }
        }

        //unzip the file
        try
        {
            string unzipLocation = await UnZipCollection(satchelPath);
            var identifier = Path.GetFileName(unzipLocation);

            //Load collection once
            CodexCollection collection = new CodexCollection(identifier);
            var xmlservice = repositories[StorageStrategy.Xml];
            CollectionLoadResult loadResult = xmlservice.Load(collection);
            if (loadResult is CollectionLoadFailed loadFailed)
            {
                logger.Warn($"Loaded {identifier} from {satchelPath} with unreadable save files. {loadFailed.Message}");
            }

            //Image paths need to be updated to point to the dir where the files where extracted
            foreach(var codex in collection.AllCodices)
            {
                codex.CoverArtPath = coverStorageService.GetCoverPath(collection, codex);
            }

            xmlservice.SaveCodices(collection);

            return collection;
        }
        catch (Exception ex)
        {
            logger.Warn($"Failed to read {satchelPath}", ex);
            return null;
        }
    }

    /// <summary>
    /// Unzips a collection stored in a satchel file
    /// </summary>
    /// <param name="zipFile">Path to the satchel file</param>
    /// <returns>Path to unzipped folder</returns>
    private async Task<string> UnZipCollection(string zipFile)
    {
        string fileName = Path.GetFileName(zipFile);
        string tmpCollectionPath = Path.Combine(applicationDataService.UserDataPath, Constants.DIR_COLLECTIONS, $"__{fileName}");

        //make sure any previous temp data is gone
        ioService.ClearTmpData(tmpCollectionPath);

        ProgressTracker progressTracker = new(Quantities.FileSize);

        try
        {
            await progressTrackingManager.RunAsync(progressTracker, $"Reading {fileName}...",
                async (tracker, ct) =>
                {
                    //unzip the file to tmp folder
                    await using var archive = await ZipArchive.OpenAsyncArchive(zipFile, cancellationToken: ct);

                    //extract on a background thread; SharpCompress reports byte progress into the tracker
                    Directory.CreateDirectory(tmpCollectionPath);
                    await archive.WriteToDirectoryAsync(tmpCollectionPath, progress: tracker, cancellationToken: ct);
                });
        }
        catch(OperationCanceledException)
        {
            logger.Info($"Import of {zipFile} was canceled");
            ioService.ClearTmpData(tmpCollectionPath);
        }

        return tmpCollectionPath;
    }

    #endregion

    #region Export

    public async Task ExportCollection(CodexCollection collection, IStorageFile? file, bool includeFiles, bool includeCovers)
    {
        try
        {
            if (file == null)
            {
                file = await filesService.SaveFileAsync(new()
                {
                    FileTypeChoices = [SatchelExtensionFilter],
                    SuggestedFileName = $"{collection.Name}",
                    DefaultExtension = Constants.SatchelExtension,
                });
                if (file == null) return;
            }

            await using var archive = await ZipArchive.CreateAsyncArchive();

            //Add the files themselves as well as cover art if requested.
            if (includeFiles)
            {
                await AddUserFilesToArchive(collection, archive);
            }
            else
            {
                foreach(var codex in collection.AllCodices)
                {
                    //Clear the paths as they will point to files that aren't there anyway
                    codex.Sources.File = null;
                }
            }

            if (includeCovers)
            {
                await AddCoversToArchive(collection, archive);
            }

            //Now add metadata files
            await AddCollectionToArchive(archive, collection);

            //Add the version so we can check compatibility when importing
            SatchelInfo info = new(applicationService.Version);
            using var infoStream = new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(info));
            await archive.AddEntryAsync(Constants.SatchelInfoFileName, infoStream);

            //Only the final write runs in the background as it does the actual IO
            ProgressTracker progressTracker = new(Quantities.FileSize);

            try
            {
                await progressTrackingManager.RunAsync(progressTracker, $"Exporting {collection.Name}",
                    async (tracker, ct) =>
                    {
                        await using var stream = await file.OpenWriteAsync();
                        var writerOptions = new ZipWriterOptions(CompressionType.None)
                        {
                            Progress = tracker
                        };

                        await archive.SaveToAsync(stream, writerOptions, ct);
                    });
            }
            catch(OperationCanceledException)
            {
                logger.Info($"Export of {collection.Name} was canceled");
                await file.DeleteAsync();
                return;
            }

            logger.Info($"Exported {collection.Name} to {file.TryGetLocalPath()}");
        }
        catch (Exception ex)
        {
            logger.Error("Export failed", ex);
        }
        finally
        {
            file?.Dispose();
        }
    }

    public async Task ExportTags(CodexCollection collection)
    {
        //satchel uses xml files 
        var repo = repositories[StorageStrategy.Xml];

        using var selectedFile = await filesService.SaveFileAsync(new()
        {
            FileTypeChoices = [SatchelExtensionFilter],
            SuggestedFileName = $"{collection.Name}_Tags",
            DefaultExtension = Constants.SatchelExtension,
        });

        if (selectedFile == null) return;

        //Create archive
        await using var archive = await ZipArchive.CreateAsyncArchive();

        //Add Tags
        using var stream = new MemoryStream();
        bool savedTags = repo.SaveTags(collection, stream);
        if (!savedTags)
        {
            logger.Warn($"Failed to save tags for {collection.Name} during export");
            return;
        }
        await archive.AddEntryAsync(TagsFileName, stream);

        //write archive
        var options = new ZipWriterOptions(CompressionType.None);
        await using var targetStream = await selectedFile.OpenWriteAsync();
        await archive.SaveToAsync(targetStream, options);

        logger.Info($"Exported Tags from {collection.Name} to {selectedFile.TryGetLocalPath()}");
    }

    public void CompressUserDataToZip(string zipPath)
    {
        //In caes zip already exists with same name, delete it first
        if (File.Exists(zipPath))
        {
            try
            {
                File.Delete(zipPath);
            }
            catch (Exception ex)
            {
                logger.Error("A backup with the same name already exists and could not be removed", ex);
                return;
            }
        }

        try
        {
            //zip up collections, easiest with system.IO.Compression
            System.IO.Compression.ZipFile.CreateFromDirectory(applicationDataService.UserDataPath, zipPath,
                System.IO.Compression.CompressionLevel.Optimal, false);
        }
        catch (Exception ex)
        {
            logger.Error("Backup failed", ex);
        }
    }

    private async Task AddCollectionToArchive(IWritableAsyncArchive<ZipWriterOptions> archive, CodexCollection collection)
    {
        var repo = repositories[StorageStrategy.Xml];

        //Add codices
        var codicesStream = new MemoryStream();
        repo.SaveCodices(collection, codicesStream);
        await archive.AddEntryAsync(CodicesFileName, codicesStream);

        //Add Tags
        var tagsStream = new MemoryStream();
        repo.SaveTags(collection, tagsStream);
        await archive.AddEntryAsync(TagsFileName, tagsStream);

        //Add Info
        var infoStream = new MemoryStream();
        repo.SaveInfo(collection, infoStream);
        await archive.AddEntryAsync(CollectionInfoFileName, infoStream);
    }
    
    private async static Task AddUserFilesToArchive(CodexCollection collection, IWritableAsyncArchive<ZipWriterOptions> archive)
    {
        //Change Codex Path to relative and add those files if the options is set
        var fileSnapshots = collection.AllCodices
            .Where(codex => codex.Sources.HasOfflineSource())
            .Select(codex => codex.Sources.File)
            .RemoveNulls()
            .ToList();

        string commonFolder = PathUtils.GetCommonFolder(fileSnapshots.Select(f => f.RealPath).ToList());

        if(fileSnapshots.Count == 1)
        {
            //single file will share full path with itself, including file name, so we need to get the directory instead
            commonFolder = Path.GetDirectoryName(fileSnapshots[0].RealPath) ?? string.Empty;
        }

        foreach (var fileSnapshot in fileSnapshots)
        {
            string relativePath = fileSnapshot.RealPath[commonFolder.Length..]
                .TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            //Add the file
            if (File.Exists(fileSnapshot.AccessPath))
            {
                await archive.AddEntryAsync(Path.Combine(Constants.DIR_FILES, relativePath), fileSnapshot.AccessPath);
            }

            //keep the relative path and make it portable, will be used during import to link the included files
            string portablePath = PathUtils.ToPortablePath(relativePath);
            fileSnapshot.AccessPath = portablePath;
            fileSnapshot.RealPath = portablePath;
        }
    }

    private async static Task AddCoversToArchive(CodexCollection collection, IWritableAsyncArchive<ZipWriterOptions> archive)
    {
        var itemsWithCovers = collection.AllCodices
            .Where(codex => File.Exists(codex.CoverArtPath))
            .ToList();
        string commonFolder = PathUtils.GetCommonFolder(itemsWithCovers.Select(codex => codex.CoverArtPath).ToList());

        if (itemsWithCovers.Count == 1)
        {
            //single file will share full path with itself, including file name, so we need to get the directory instead
            commonFolder = Path.GetDirectoryName(itemsWithCovers[0].CoverArtPath) ?? string.Empty;
        }

        foreach (Codex codex in itemsWithCovers)
        {
            string relativePath = codex.CoverArtPath[commonFolder.Length..]
                .TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            //Add the file
            await archive.AddEntryAsync(Path.Combine(Constants.DIR_COVERS, relativePath), codex.CoverArtPath);

            //keep the relative path and make it portable, will be used during import to link the included files
            codex.CoverArtPath = PathUtils.ToPortablePath(relativePath);
        }
    }

    #endregion
}