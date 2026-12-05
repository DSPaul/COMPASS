using Avalonia.Input;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.Input;
using COMPASS.Common.Domain;
using COMPASS.Common.Features.CodexCollections;
using COMPASS.Common.Features.Covers;
using COMPASS.Common.Features.Tags;
using COMPASS.Infra.Avalonia.DragDrop;
using COMPASS.Infra.Avalonia.Mvvm;
using COMPASS.Infra.Collections;
using COMPASS.Infra.DependencyInjection;
using COMPASS.Infra.Logging;
using COMPASS.Infra.Text;
using System.Collections.ObjectModel;
using System.Collections.Specialized;

namespace COMPASS.Common.Features.Codices;

public class CodexViewModel : ModelViewModelBase<Codex>
{
    private readonly ILogger _logger;
    private readonly ICoverService _coverService;
    private readonly CodexOperations _codexOperations;
    private readonly CodexCollectionVM _codexCollectionVM;

    private bool _isDisposed;

    #region Constructors

    public CodexViewModel(ILogger logger, ICoverService coverService, CodexOperations codexOperations, Codex codex, CodexCollectionVM codexCollectionVM) : base(codex)
    {
        _logger = logger;
        _coverService = coverService;
        _codexOperations = codexOperations;
        _codexCollectionVM = codexCollectionVM;

        Tags = new ReadOnlyCollection<TagViewModel>(GetTagVms());
        
        codex.Authors.CollectionChanged += OnCollectionChanged;
        codex.Tags.CollectionChanged += OnCollectionChanged;
        codex.CoverChanged += CodexOnCoverChanged;
        
        //Derived properties
        _derivedProperties.Add(nameof(Codex.Title), [nameof(SortingTitle), nameof(SortingTitleContainsNumbers)]);
        _derivedProperties.Add(nameof(Codex.UserDefinedSortingTitle), [nameof(SortingTitle), nameof(SortingTitleContainsNumbers)]);
        _derivedProperties.Add(nameof(Codex.Authors), [nameof(AuthorsAsString)]);
        _derivedProperties.Add(nameof(Codex.Tags), [nameof(OrderedTags)]);
        _derivedProperties.Add(nameof(Codex.ReleaseDate), [nameof(ReleaseDateAsString)]);
        
        //Validation
        AddValidation(nameof(PageCount), ValidatePageCount);

        DropManager = CreateDropManager();
    }

    #endregion

    #region Properties

    #region COMPASS related Metadata

    public DropManager DropManager { get; }

    public int Id => _model.Id;
    public Guid GlobalId => _model.GlobalId;
    
    private Bitmap? _thumbnail;
    public Task<Bitmap?> Thumbnail => _thumbnail == null ? LoadOrCreateThumbnail() : Task.FromResult<Bitmap?>(_thumbnail);

    // Bound controls hold the displayed bitmap strongly. Keep only a weak cache so visiting
    // an item doesn't retain its full-size cover for the lifetime of the collection.
    private WeakReference<Bitmap>? _cachedCover;
    public Bitmap? Cover
    {
        get
        {
            if (_isDisposed) return null;
            if (_cachedCover?.TryGetTarget(out Bitmap? cover) == true) return cover;
            return LoadCover();
        }
    }

    #endregion

    #region Codex related Metadata

    public string Title
    {
        get => _model.Title;
        set => _model.Title = value;
    }

    /// <summary>
    /// Sorting title defined by the user, will only have a value if it is different from the title
    /// </summary>
    public string SortingTitle
    {
        get => (string.IsNullOrEmpty(_model.UserDefinedSortingTitle) ? _model.Title : _model.UserDefinedSortingTitle).PadNumbers();
        set => _model.SortingTitle = value;
    }
    public bool SortingTitleContainsNumbers => RegexConstants.Numbers().IsMatch(SortingTitle);
    public string ZeroPaddingExplainer =>
        "What's with all the 0's? \n \n" +
        "Zero-padding numbers ensures numerical sorting instead of alphabetical sorting. \n" +
        "Consider the numbers 1, 2, 13, and 20. \n" +
        "Without zero-padding, they would be sorted alphabetically as 1, 13, 2, 20. \n" +
        "However, with zero-padding, the order becomes 01, 02, 13, 20. \n";

    public ObservableCollection<string> Authors => _model.Authors;
    public string AuthorsAsString
    {
        get
        {
            string str = Authors.Count switch
            {
                1 => Authors[0],
                > 1 => String.Join(", ", Authors.OrderBy(a => a)),
                _ => ""
            };
            return str;
        }
    }
    
    public string Publisher
    {
        get => _model.Publisher;
        set => _model.Publisher = value;
    }
    
    public string Description
    {
        get => _model.Description;
        set => _model.Description = value;
    }
    
    public DateTime? ReleaseDate
    {
        get => _model.ReleaseDate;
        set => _model.ReleaseDate = value;
    }

    public string ReleaseDateAsString => ReleaseDate == null ? "" : ReleaseDate.Value.ToString("dd/MM/yyyy");
    
    public int PageCount
    {
        get => _model.PageCount;
        set=> _model.PageCount = value;
    }
    
    public string Version
    {
        get => _model.Version;
        set => _model.Version = value;
    }

    #endregion

    #region User related Metadata
    
    public IReadOnlyCollection<TagViewModel> Tags { get; private set; }

    //order them in same order as allTags by starting with allTags and keeping the ones we need using intersect
    public IReadOnlyList<TagViewModel> OrderedTags => _model.Collection.RootTags.Flatten()
                                                                                .Intersect(_model.Tags)
                                                                                .Select(_codexCollectionVM.GetTagVm)
                                                                                .ToList();
    
    public bool PhysicallyOwned
    {
        get => _model.PhysicallyOwned;
        set => _model.PhysicallyOwned = value;
    }
    
    public int Rating
    {
        get => _model.Rating;
        set => _model.Rating = value;
    }
    
    public bool Favorite
    {
        get => _model.Favorite;
        set => _model.Favorite = value;
    }

    #endregion

    #region User behaviour metadata
    public DateTime DateAdded => _model.DateAdded;

    public DateTime LastOpened
    {
        get => _model.LastOpened;
        set => _model.LastOpened = value;
    }
    
    public int OpenedCount
    {
        get => _model.OpenedCount;
        set => _model.OpenedCount = value;
    }

    #endregion
    
    public SourceSet Sources => _model.Sources;
    #endregion

    #region Validation
    
    private void ValidatePageCount()
    {
        if (PageCount < 0)
        {
            AddError(nameof(PageCount), "Pagecount must be a positive number.");
        }
    }

    #endregion

    #region Methods

    private Bitmap? LoadCover()
    {
        try
        {
            Bitmap cover = File.Exists(_model.CoverArtPath)
                ? new Bitmap(_model.CoverArtPath)
                : AssetsService.GetPlaceholder(_model);
            _cachedCover = new(cover);
            return cover;
        }
        catch (Exception ex)
        {
            _logger.Error("Failed to load cover", ex);
            return null;
        }
    }

    private async Task<Bitmap?> LoadOrCreateThumbnail()
    {
        try
        {
            return await Task.Run(() =>
            {
                string? thumbnailPath = _coverService.EnsureThumbnailFile(_model);
                if (thumbnailPath != null)
                {
                    return _thumbnail = new Bitmap(thumbnailPath);
                }

                // Cover exists but thumbnail could not be created (e.g. corrupt cover
                // that is being re-fetched) -> blank for now, CoverChanged will retry.
                if (File.Exists(_model.CoverArtPath))
                {
                    return null;
                }

                return _thumbnail = AssetsService.GetPlaceholder(_model);
            });
        }
        catch (Exception ex)
        {
            _logger.Error("Failed to load thumbnail", ex); 
            return null;
        }
    }

    private IList<TagViewModel> GetTagVms() => _model.Tags.Select(_codexCollectionVM.GetTagVm).ToList();
    
    private DropManager CreateDropManager() => new DropManager()
        .AddHandler(new DropHandler<Tag>(TagDataTransfer.TagFormat, DragDropEffects.Link)
        {
            OnDroppedSingle = tag => _model.Tags.AddIfMissing(tag),
            CanDrop = tag => !tag.IsGroup,
            AdornerFactory = tags => new DropTagAdorner(tags[0]) { Format = "Assign tag {0}" },
        });

    private void OnCollectionChanged(object? o, NotifyCollectionChangedEventArgs args)
    {
        if (o == _model.Tags)
        {
            Tags = new ReadOnlyCollection<TagViewModel>(GetTagVms());
            
            HandlePropertyChanged(nameof(Tags));
        }
        else if (o == _model.Authors)
        {
            HandlePropertyChanged(nameof(Authors));
        }
    }
    
    private void CodexOnCoverChanged(object? sender, EventArgs e)
    {
        _cachedCover = null;
        _thumbnail = null;
        OnPropertyChanged(nameof(Cover));
        OnPropertyChanged(nameof(Thumbnail));
    }
    
    public override void Dispose()
    {
        // A binding can outlive this view model. Avalonia releases the native bitmap when
        // its last reference goes away; explicitly disposing it here would invalidate the binding.
        _isDisposed = true;
        _thumbnail = null;
        _cachedCover = null;

        _model.Authors.CollectionChanged -= OnCollectionChanged;
        _model.Tags.CollectionChanged -= OnCollectionChanged;
        _model.CoverChanged -= CodexOnCoverChanged;
        
        base.Dispose();
    }
    
    #endregion

    #region Commands

    //Open codex
    public AsyncRelayCommand OpenCodexCommand => field ??= new(OpenCodex, CanOpenCodex);
    private async Task<bool> OpenCodex() => await _codexOperations.OpenCodex(_model);
    private bool CanOpenCodex() => _codexOperations.CanOpenCodex(_model);
    
    //Open codex Offline
    public AsyncRelayCommand OpenCodexLocallyCommand => field ??= new(OpenCodexLocally, CanOpenCodexLocally);
    private async Task<bool> OpenCodexLocally() => await _codexOperations.OpenCodexLocally(_model);
    private bool CanOpenCodexLocally() => _codexOperations.CanOpenCodexLocally(_model);

    //Open codex Online
    public AsyncRelayCommand OpenCodexOnlineCommand => field ??= new(OpenCodexOnline, CanOpenCodexOnline);
    private async Task OpenCodexOnline() => await _codexOperations.OpenCodexOnline(_model);
    private bool CanOpenCodexOnline() => _codexOperations.CanOpenCodexOnline(_model);
    
    //Edit File
    public AsyncRelayCommand EditCodexCommand => field ??= new(EditCodex);
    private async Task EditCodex() => await _codexOperations.EditCodex(_model);
    
    //Toggle Favorite
    public RelayCommand FavoriteCodexCommand => field ??= new(FavoriteCodex);
    private void FavoriteCodex() => _codexOperations.FavoriteCodex(_model);

    //Show in Explorer
    public RelayCommand ShowInExplorerCommand => field ??= new(ShowInExplorer, CanOpenCodexLocally);
    private void ShowInExplorer() => _codexOperations.ShowInExplorer(_model);
    
    //Move Codex to other CodexCollection
    public AsyncRelayCommand<string> MoveToCollectionCommand => field ??= new(MoveToCollection);
    private async Task MoveToCollection(string? targetCollectionIdentifier)
    {
        if (string.IsNullOrEmpty(targetCollectionIdentifier)) return;
        await _codexOperations.MoveToCollection(targetCollectionIdentifier, [_model]);
    }
    
    //Delete Codex
    public AsyncRelayCommand DeleteCodexCommand => field ??= new(DeleteCodex);
    private async Task DeleteCodex() => await _codexOperations.DeleteCodex(_model);
    

    //Banish Codex
    public AsyncRelayCommand BanishCodexCommand => field ??= new(BanishCodex);
    private async Task BanishCodex() => await _codexOperations.BanishCodex(_model);

    //Get Metadata
    public AsyncRelayCommand GetMetadataCommand => field ??= new(GetMetadata);
    private async Task GetMetadata() => await _codexOperations.FetchMetadata(_model);
    
    //Get Cover
    public AsyncRelayCommand GetCoverCommand => field ??= new(GetCover);
    private async Task GetCover() => await _codexOperations.GetCover(_model);
    
    #endregion
}

[Factory]
public class CodexViewModelFactory(ILogger logger, Lazy<CodexOperations> codexOperations, ICoverService coverService)
{
    public CodexViewModel Create(Codex codex, CodexCollectionVM parentCollectionVm)
        => new(logger, coverService, codexOperations.Value, codex, parentCollectionVm);
}
