using COMPASS.Common.Features.CodexCollections;
using COMPASS.Common.Features.Codices;
using COMPASS.Common.Features.ISBN;
using COMPASS.Infra.Avalonia.Files;
using COMPASS.Infra.Avalonia.Modal;
using COMPASS.Infra.Collections;
using COMPASS.Infra.DependencyInjection;
using COMPASS.Infra.Avalonia.Validation;
using COMPASS.Common.Domain;
using COMPASS.Common.Features.Tabs;
using Avalonia.Platform.Storage;
namespace COMPASS.Common.Features.ImportExport
{
    public class ImportViewModel : ValidatableViewModelBase
    {
        private readonly CodexEditViewModelFactory _codexEditViewModelFactory;
        private readonly ImportFilesViewModelFactory _importFilesViewModelFactory;
        private readonly ImportURLViewModelFactory _importURLViewModelFactory;
        private readonly ISBNScannerViewModelFactory _isbnScannerViewModelFactory;
        private readonly IFilesService _filesService;
        private readonly CodexCollectionOperations _codexCollectionOperations;
        private readonly CollectionManager _collectionManager;
        private readonly IActiveTabContext _activeTabContext;

        public ImportViewModel(
            CodexEditViewModelFactory codexEditViewModelFactory, 
            ImportFilesViewModelFactory importFilesViewModelFactory, 
            ImportURLViewModelFactory importURLViewModelFactory,
            ISBNScannerViewModelFactory isbnScannerViewModelFactory,
            IFilesService filesService,
            CodexCollectionOperations codexCollectionOperations,
            CollectionManager collectionManager,
            IActiveTabContext activeTabContext,
            string targetCollectionId)
        {
            _codexEditViewModelFactory = codexEditViewModelFactory;
            _importURLViewModelFactory = importURLViewModelFactory;
            _importFilesViewModelFactory = importFilesViewModelFactory;
            _isbnScannerViewModelFactory = isbnScannerViewModelFactory;
            _filesService = filesService;
            _codexCollectionOperations = codexCollectionOperations;
            _collectionManager = collectionManager;
            _activeTabContext = activeTabContext;
            _targetcollectionId = targetCollectionId;
        }

        private readonly string _targetcollectionId;
        
        public async Task Import(ImportSource source) => await Import(source, _targetcollectionId).ConfigureAwait(false);
        private async Task Import(ImportSource source, string targetCollectionId)
        {
            List<FileSnapshot> filesToImport;
            switch (source)
            {
                case ImportSource.File:
                    filesToImport = await ChooseFiles();
                    IList<Codex> importedCodices = await _codexCollectionOperations.ImportFilesAsync(filesToImport, targetCollectionId);
                    _activeTabContext.ActiveTab?.SelectCodices(importedCodices);
                    break;
                case ImportSource.Folder:
                    using (ImportFilesViewModel folderVM = _importFilesViewModelFactory.Create(targetCollectionId, autoImport: false))
                    {
                        await folderVM.Import();
                    }
                    break;
                case ImportSource.Manual:
                    await ImportManual();
                    break;
                case ImportSource.GmBinder:
                case ImportSource.Homebrewery:
                case ImportSource.GoogleDrive:
                case ImportSource.GenericURL:
                    await ImportURL(source);
                    break;
                case ImportSource.ISBN:
                    await ImportISBN();
                    break;
            }
        }

        private async Task<List<FileSnapshot>> ChooseFiles()
        {
            var files = await _filesService.OpenFilesAsync(new()
            {
                AllowMultiple = true,
            }).ConfigureAwait(false);

            if (!files.Any()) return [];

            List<FileSnapshot> fileSnapshots = files
                .Select(file => file.TryGetLocalPath())
                .RemoveNulls()
                .Select(localPath => new FileSnapshot(localPath))
                .ToList();

            foreach (var file in files)
            {
                file.Dispose();
            }

            return fileSnapshots;
        }

        private async Task ImportManual()
        {
            using var handle = _collectionManager.LoadCollection(_targetcollectionId);
            CodexEditViewModel vm = _codexEditViewModelFactory.Create(_codexCollectionOperations.CreateNewCodex(handle!.CollectionVM.Collection), createNew: true);
            await WindowManager.OpenModal(vm);
        }

        private async Task ImportURL(ImportSource source)
        {
            ImportURLViewModel importVM = _importURLViewModelFactory.Create(source);
            await WindowManager.OpenModal(importVM);
        }

        private async Task ImportISBN()
        {
            ISBNScannerViewModel importVM = _isbnScannerViewModelFactory.Create();
            await WindowManager.OpenModal(importVM);
        }
    }

    [Factory]
    public class ImportViewModelFactory(
        CodexEditViewModelFactory codexEditViewModelFactory,
        ImportFilesViewModelFactory importFilesViewModelFactory,
        ImportURLViewModelFactory importURLViewModelFactory,
        ISBNScannerViewModelFactory isbnScannerViewModelFactory,
        IFilesService filesService,
        CodexCollectionOperations codexCollectionOperations,
        CollectionManager collectionManager,
        IActiveTabContext activeTabContext)
    {
        public ImportViewModel Create(string targetCollectionId)
            => new(codexEditViewModelFactory, importFilesViewModelFactory, importURLViewModelFactory, isbnScannerViewModelFactory, filesService, codexCollectionOperations, collectionManager, activeTabContext, targetCollectionId);
    }
}
