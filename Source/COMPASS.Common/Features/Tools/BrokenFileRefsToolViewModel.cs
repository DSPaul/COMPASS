using CommunityToolkit.Mvvm.Input;
using COMPASS.Common.Features.CodexCollections;
using COMPASS.Common.Features.Codices;
using COMPASS.Common.Features.Filtering;
using COMPASS.Common.Features.Filtering.Filters;
using COMPASS.Common.Features.Layouts;
using COMPASS.Infra.DependencyInjection;
using COMPASS.Common.Domain;
using COMPASS.Infra.Avalonia.Validation;
using COMPASS.Common.Features.Tabs;
using COMPASS.Infra.Avalonia.Files;

namespace COMPASS.Common.Features.Tools;

public class BrokenFileRefsToolViewModel : ValidatableViewModelBase, IToolViewModel, IDisposable
{
    private readonly CodexOperations _codexOperations;
    private readonly TabsViewModel _tabsViewModel;
    private readonly IFilesService _filesService;

    public BrokenFileRefsToolViewModel(CodexOperations codexOperations, CollectionManager collectionManager, TabsViewModel tabsViewModel, IFilesService filesService)
    {
        _codexOperations = codexOperations;
        _tabsViewModel = tabsViewModel;
        _filesService = filesService;
        SelectedCollectionVm = collectionManager.CollectionVms.SingleOrDefault(vm => vm.Identifier == tabsViewModel.ActiveTab?.CollectionVM.Identifier);
    }

    #region IToolViewModel

    public string Name => "Fix broken references to local files";

    #endregion

    private CollectionHandle? _selectedCollectionHandle;

    //TODO show a dropdown in the UI somewhere
    private CodexCollectionVM? _selectedCollectionVm;
    public CodexCollectionVM? SelectedCollectionVm
    {
        get => _selectedCollectionVm;
        set
        {
            _selectedCollectionHandle?.Dispose();
            SetProperty(ref _selectedCollectionVm, value);
            _selectedCollectionHandle = _selectedCollectionVm?.Load();
        }
    }
    
    public IEnumerable<Codex> BrokenCodices => SelectedCollectionVm?.Collection.AllCodices
        //HasOfflineSource check so the message doesn't count codices that never had a path to begin with
        .Where(codex => codex.Sources.HasOfflineSource() && !Path.Exists(codex.Sources.File.AccessPath)) ?? [];

    public int BrokenCodicesAmount => BrokenCodices.Count();
    public string BrokenCodicesMessage => $"Broken references detected: {BrokenCodicesAmount}.";

    // The old folder may no longer exist, so select its saved path rather than
    // asking a file picker to open it. Include ancestors for whole-library moves.
    public IEnumerable<string> BrokenFolderPaths
    {
        get
        {
            HashSet<string> folderPaths = new(StringComparer.Ordinal);
            foreach (Codex codex in BrokenCodices)
            {
                string? folderPath = Path.GetDirectoryName(codex.Sources.File?.RealPath);
                while (!string.IsNullOrEmpty(folderPath))
                {
                    folderPaths.Add(folderPath);
                    folderPath = Path.GetDirectoryName(folderPath);
                }
            }

            return folderPaths.OrderBy(folderPath => folderPath, StringComparer.Ordinal);
        }
    }

    private string? _oldFolderPath;
    public string? OldFolderPath
    {
        get => _oldFolderPath;
        set => SetProperty(ref _oldFolderPath, value);
    }

    private string? _newFolderPath;
    public string? NewFolderPath
    {
        get => _newFolderPath;
        set => SetProperty(ref _newFolderPath, value);
    }

    public AsyncRelayCommand PickNewFolderCommand => field ??= new(PickNewFolder);

    private async Task PickNewFolder()
    {
        var selectedFolders = await _filesService.OpenFoldersAsync(new()
        {
            Title = "Select the new folder",
            AllowMultiple = false
        });
        try
        {
            if (selectedFolders.Count > 0)
            {
                NewFolderPath = selectedFolders[0].Path.LocalPath;
            }
        }
        finally
        {
            foreach (var selectedFolder in selectedFolders)
            {
                selectedFolder.Dispose();
            }
        }
    }

    private void BrokenCodicesChanged()
    {
        OnPropertyChanged(nameof(BrokenCodices));
        OnPropertyChanged(nameof(BrokenCodicesAmount));
        OnPropertyChanged(nameof(BrokenCodicesMessage));
        OnPropertyChanged(nameof(BrokenFolderPaths));
    }

    private RelayCommand? _showBrokenCodicesCommand;
    public RelayCommand ShowBrokenCodicesCommand => _showBrokenCodicesCommand ??= new(ShowBrokenCodices);
    private void ShowBrokenCodices()
    {
        if (SelectedCollectionVm is null || _selectedCollectionHandle is null) return;
        
        //TODO: if the collection is already open in a tab with no filters, switch to it and apply
        //if not, open a new tab to apply the filter
        //Always open new tab for now
        FiltersState filtersState = new();
        filtersState.IncludedFilters.Add(new HasBrokenPathFilter());
        _tabsViewModel.CreateTab(SelectedCollectionVm, filtersState, CodexLayout.List);
    }

    //Rename the refs
    private int _amountRenamed = 0;

    public int AmountRenamed
    {
        get => _amountRenamed;
        set
        {
            SetProperty(ref _amountRenamed, value);
            OnPropertyChanged(nameof(RenameCompleteMessage));
            BrokenCodicesChanged();
        }
    }

    public string RenameCompleteMessage => $"Renamed path to fix reference on {AmountRenamed} items.";

    private RelayCommand<IList<object>>? _renameFolderRefCommand;
    public RelayCommand<IList<object>> RenameFolderRefCommand => _renameFolderRefCommand ??= new(RenameFolderReferences);

    private void RenameFolderReferences(IList<object>? args)
    {
        if (args is null || args.Count != 2)
        {
            return;
        }

        RenameFolderReferences(args[0] as string, args[1] as string);
    }

    private void RenameFolderReferences(string? oldPath, string? newPath)
    {
        if (SelectedCollectionVm is null || _selectedCollectionHandle is null) return;
        
        if (string.IsNullOrWhiteSpace(oldPath) || newPath is null) return;

        AmountRenamed = 0;
        foreach (Codex codex in SelectedCollectionVm.Collection.AllCodices)
        {
            if (!codex.Sources.HasOfflineSource() || //If no file referenced
                File.Exists(codex.Sources.File.AccessPath) || //or reference file exists
                !codex.Sources.File.RealPath.Contains(oldPath)) //or path does not contain the substring that is being replaced
            {
                continue;
            }


            string updatedPath = codex.Sources.File.RealPath.Replace(oldPath, newPath);
            if (!File.Exists(updatedPath)) continue;
            codex.Sources.File = new FileSnapshot(updatedPath);
            AmountRenamed++;
        }

        _selectedCollectionHandle.SaveCodices();
    }

    //remove refs from codices
    private RelayCommand? _removeBrokenRefsCommand;
    public RelayCommand RemoveBrokenRefsCommand => _removeBrokenRefsCommand ??= new(RemoveBrokenReferences);
    private void RemoveBrokenReferences()
    {
        if (SelectedCollectionVm is null || _selectedCollectionHandle is null) return;
        
        foreach (Codex codex in BrokenCodices)
        {
            codex.Sources.File = null;
        }

        BrokenCodicesChanged();
        _selectedCollectionHandle.SaveCodices();
    }

    //Remove Codices with broken refs
    private AsyncRelayCommand? _removeCodicesWithBrokenRefsCommand;
    public AsyncRelayCommand RemoveCodicesWithBrokenRefsCommand => _removeCodicesWithBrokenRefsCommand ??= new(RemoveCodicesWithBrokenRefs);
    private async Task RemoveCodicesWithBrokenRefs()
    {
        if (SelectedCollectionVm is null || _selectedCollectionHandle is null) return;
        
        await _codexOperations.DeleteCodices(BrokenCodices.ToList(), true);
        BrokenCodicesChanged();
    }

    public void Dispose()
    {
        _selectedCollectionHandle?.Dispose();
    }
}

[Factory]
public class BrokenFileRefsToolViewModelFactory(CodexOperations codexOperations, CollectionManager collectionManager, TabsViewModel tabsViewModel, IFilesService filesService)
{
    public BrokenFileRefsToolViewModel Create() => new(codexOperations, collectionManager, tabsViewModel, filesService);
}
