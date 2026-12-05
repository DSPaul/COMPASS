using COMPASS.Common.Features.ImportExport;
using COMPASS.Tests.Common.Mocks;
using COMPASS.Common.Domain;

namespace COMPASS.UnitTests.Features.ImportExport;

[TestFixture]
public class ImportFolderViewModelTests
{
    private string _tempRoot = null!;
    private MockLogger _logger = null!;
    private FolderFactory _folderFactory = null!;

    private FileSnapshot _rootPdf = null!;
    private FileSnapshot _rootTxt = null!;
    private FileSnapshot _subAPdf1 = null!;
    private FileSnapshot _subAPdf2 = null!;
    private FileSnapshot _subBEpub = null!;
    private List<FileSnapshot> _allFiles = null!;

    [SetUp]
    public void SetUp()
    {
        _logger = new MockLogger();
        var mockIOService = new MockIOService(new MockFilesService(), _logger);
        _folderFactory = new FolderFactory(_logger, mockIOService);

        _tempRoot = Path.Combine(Path.GetTempPath(), $"CompassImportTest_{Guid.NewGuid()}");
        string subADirectory = Path.Combine(_tempRoot, "subA");
        string subBDirectory = Path.Combine(_tempRoot, "subB");
        Directory.CreateDirectory(subADirectory);
        Directory.CreateDirectory(subBDirectory);

        _rootPdf = CreateEmptyFile(_tempRoot, "root.pdf");
        _rootTxt = CreateEmptyFile(_tempRoot, "notes.txt");
        _subAPdf1 = CreateEmptyFile(subADirectory, "a1.pdf");
        _subAPdf2 = CreateEmptyFile(subADirectory, "a2.pdf");
        _subBEpub = CreateEmptyFile(subBDirectory, "b1.epub");
        _allFiles = [_rootPdf, _rootTxt, _subAPdf1, _subAPdf2, _subBEpub];
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    [Test]
    public void OpenEditWindowWhenDone_DefaultsToFalse()
    {
        var dialogVm = CreateDialogVm(isAutoImport: false, new CollectionInfo());

        Assert.That(dialogVm.OpenEditWindowWhenDone, Is.False);
    }

    [Test]
    public void IncludeSubfolders_DefaultsToTrue()
    {
        var dialogVm = CreateDialogVm(isAutoImport: false, new CollectionInfo());

        Assert.That(dialogVm.IncludeSubfolders, Is.True);
        Assert.That(dialogVm.GetFilteredFiles(_allFiles), Is.EquivalentTo(_allFiles));
    }

    [Test]
    public void GetFilteredFiles_IncludeSubfoldersUnchecked_ReturnsTopLevelFilesOnly()
    {
        var dialogVm = CreateDialogVm(isAutoImport: false, new CollectionInfo());

        dialogVm.IncludeSubfolders = false;

        List<FileSnapshot> filteredFiles = dialogVm.GetFilteredFiles(_allFiles).ToList();

        Assert.That(filteredFiles, Is.EquivalentTo(new[] { _rootPdf, _rootTxt }));
    }

    [Test]
    public void GetFilteredFiles_PortalFileInSubfolder_FiltersOnAccessPath()
    {
        //In a sandbox the real path can be anywhere; the picked folders are access paths too,
        //so subfolder filtering must look at the access path
        var portalFile = new FileSnapshot { AccessPath = _subAPdf1.AccessPath, RealPath = "/home/reader/Elsewhere/a1.pdf" };
        var dialogVm = CreateDialogVm(isAutoImport: false, new CollectionInfo(), [_rootPdf, portalFile]);
        dialogVm.IncludeSubfolders = false;

        IList<FileSnapshot> filteredFiles = dialogVm.GetFilteredFiles();

        Assert.That(filteredFiles, Is.EqualTo(new[] { _rootPdf }));
    }

    [Test]
    public void GetFilteredFiles_PortalFiles_ReturnsSameSnapshotInstances()
    {
        var portalFile = new FileSnapshot { AccessPath = _rootPdf.AccessPath, RealPath = "/home/reader/Books/root.pdf" };
        var dialogVm = CreateDialogVm(isAutoImport: false, new CollectionInfo(), [portalFile]);

        IList<FileSnapshot> filteredFiles = dialogVm.GetFilteredFiles();

        Assert.That(filteredFiles.Single(), Is.SameAs(portalFile));
        Assert.That(filteredFiles.Single().RealPath, Is.EqualTo("/home/reader/Books/root.pdf"));
    }

    [Test]
    public void ExcludeFileTypes_KnownExtensionUncheckedInPreferences_DefaultsToTrue()
    {
        var collectionInfo = new CollectionInfo
        {
            FiletypePreferences = new Dictionary<string, bool>
            {
                [".pdf"] = true,
                [".txt"] = false,
                [".epub"] = true
            }
        };

        var dialogVm = CreateDialogVm(isAutoImport: false, collectionInfo);

        Assert.That(dialogVm.ExcludeFileTypes, Is.True);
        Assert.That(dialogVm.FilesToImportCount, Is.EqualTo(4));
    }

    [Test]
    public void ExcludeFileTypes_AllKnownExtensionsCheckedInPreferences_DefaultsToFalse()
    {
        var collectionInfo = new CollectionInfo
        {
            FiletypePreferences = new Dictionary<string, bool>
            {
                [".pdf"] = true,
                [".txt"] = true,
                [".epub"] = true
            }
        };

        var dialogVm = CreateDialogVm(isAutoImport: false, collectionInfo);

        Assert.That(dialogVm.ExcludeFileTypes, Is.False);
    }

    [Test]
    public void GetFilteredFiles_StoredExclusionWithoutExclusionEnabled_ReturnsAllFiles()
    {
        var collectionInfo = new CollectionInfo
        {
            FiletypePreferences = new Dictionary<string, bool>
            {
                [".pdf"] = true,
                [".txt"] = false,
                [".epub"] = true
            }
        };
        var dialogVm = CreateDialogVm(isAutoImport: false, collectionInfo);
        dialogVm.ExcludeFileTypes = false;

        List<FileSnapshot> filteredFiles = dialogVm.GetFilteredFiles(_allFiles).ToList();

        Assert.That(filteredFiles, Is.EquivalentTo(_allFiles));
    }

    [Test]
    public void ToggleAllKnownFileTypesCommand_AllImported_ExcludesEveryKnownExtension()
    {
        var collectionInfo = new CollectionInfo
        {
            FiletypePreferences = new Dictionary<string, bool>
            {
                [".pdf"] = true,
                [".txt"] = true,
                [".epub"] = true
            }
        };
        var dialogVm = CreateDialogVm(isAutoImport: false, collectionInfo);
        dialogVm.ExcludeFileTypes = true;

        dialogVm.ToggleAllKnownFileTypesCommand.Execute(null);

        Assert.That(dialogVm.KnownFileTypes.Count, Is.EqualTo(3));
        Assert.That(dialogVm.KnownFileTypes.Select(fileType => fileType.ShouldImport), Is.All.False);
        Assert.That(dialogVm.ImportAllKnownFileTypes, Is.False);
        Assert.That(dialogVm.FilesToImportCount, Is.Zero);
    }

    [Test]
    public void ToggleAllKnownFileTypesCommand_PartiallyImported_ImportsEveryKnownExtension()
    {
        var collectionInfo = new CollectionInfo
        {
            FiletypePreferences = new Dictionary<string, bool>
            {
                [".pdf"] = true,
                [".txt"] = true,
                [".epub"] = true
            }
        };
        var dialogVm = CreateDialogVm(isAutoImport: false, collectionInfo);
        dialogVm.ExcludeFileTypes = true;

        Assert.That(dialogVm.ImportAllKnownFileTypes, Is.True);

        dialogVm.KnownFileTypes.Single(fileType => fileType.FileExtension == ".txt").ShouldImport = false;

        Assert.That(dialogVm.ImportAllKnownFileTypes, Is.Null);

        dialogVm.ToggleAllKnownFileTypesCommand.Execute(null);

        Assert.That(dialogVm.KnownFileTypes.Select(fileType => fileType.ShouldImport), Is.All.True);
        Assert.That(dialogVm.ImportAllKnownFileTypes, Is.True);
        Assert.That(dialogVm.FilesToImportCount, Is.EqualTo(_allFiles.Count));
    }

    [Test]
    public void ToggleAllUnknownFileTypesCommand_AllImported_ExcludesEveryNewExtension()
    {
        var dialogVm = CreateDialogVm(isAutoImport: false, new CollectionInfo());
        dialogVm.ExcludeFileTypes = true;

        dialogVm.ToggleAllUnknownFileTypesCommand.Execute(null);

        Assert.That(dialogVm.UnknownFileTypes.Count, Is.EqualTo(3));
        Assert.That(dialogVm.UnknownFileTypes.Select(fileType => fileType.ShouldImport), Is.All.False);
        Assert.That(dialogVm.ImportAllUnknownFileTypes, Is.False);
        Assert.That(dialogVm.FilesToImportCount, Is.Zero);
    }

    [Test]
    public void ToggleAllKnownFileTypesCommand_AllImported_RefreshesFileCountOnce()
    {
        var collectionInfo = new CollectionInfo
        {
            FiletypePreferences = new Dictionary<string, bool>
            {
                [".pdf"] = true,
                [".txt"] = true,
                [".epub"] = true
            }
        };
        var dialogVm = CreateDialogVm(isAutoImport: false, collectionInfo);
        dialogVm.ExcludeFileTypes = true;

        int fileCountChanges = 0;
        dialogVm.PropertyChanged += (_, eventArgs) =>
        {
            if (eventArgs.PropertyName == nameof(ImportFolderViewModel.FilesToImportCount))
            {
                fileCountChanges++;
            }
        };

        dialogVm.ToggleAllKnownFileTypesCommand.Execute(null);

        Assert.That(fileCountChanges, Is.EqualTo(1));
    }

    private ImportFolderViewModel CreateDialogVm(bool isAutoImport, CollectionInfo collectionInfo, List<FileSnapshot>? files = null)
    {
        List<Folder> folders = [_folderFactory.Create(_tempRoot)];

        return new ImportFolderViewModel(_logger, _folderFactory, isAutoImport, collectionInfo, folders, files ?? _allFiles);
    }

    private static FileSnapshot CreateEmptyFile(string directory, string fileName)
    {
        string filePath = Path.Combine(directory, fileName);
        File.WriteAllBytes(filePath, []);

        return new FileSnapshot(filePath);
    }
}
