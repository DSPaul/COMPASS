using Avalonia.Input;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.Input;
using COMPASS.Common.Features.CodexCollections;
using COMPASS.Common.Features.Covers;
using COMPASS.Common.Features.Metadata;
using COMPASS.Common.Features.Tags;
using COMPASS.Common.Features.Settings;
using COMPASS.Infra.Avalonia.Mvvm;
using COMPASS.Infra.Avalonia.Files;
using COMPASS.Infra.Avalonia.Modal;
using COMPASS.Infra.Collections;
using COMPASS.Infra.DependencyInjection;
using COMPASS.Infra.IO;
using COMPASS.Infra.Preferences;
using System.Collections.ObjectModel;
using System.Diagnostics;
using COMPASS.Common.Domain;
using COMPASS.Common.Features.Tabs;

namespace COMPASS.Common.Features.Codices
{
    public class CodexEditViewModel : EditViewModelBase<CodexViewModel, Codex>
    {
        private readonly TagEditViewModelFactory _tagEditViewModelFactory;
        private readonly ICoverService _coverService;
        private readonly IFilesService _filesService;
        private readonly IPreferencesService _preferencesService;
        private readonly CodexOperations _codexOperations;
        public CodexEditViewModel(CodexViewModelFactory codexViewModelFactory, TagEditViewModelFactory tagEditViewModelFactory,
            IFilesService filesService, IPreferencesService preferencesService, ICoverService coverService, 
            CodexOperations codexOperations, IActiveTabContext activeTabContext,
            Codex sourceCodex, bool createNew = false, CollectionTabVM? tabVm = null)
            : base(sourceCodex, createNew, codex => codexViewModelFactory.Create(codex, (tabVm ?? activeTabContext.ActiveTab)!.CollectionVM))
        {
            TabVM = tabVm ?? activeTabContext.ActiveTab ?? throw new NoTabException("An active tab is expected when editing a codex");
            _tagEditViewModelFactory = tagEditViewModelFactory;
            _filesService = filesService;
            _preferencesService = preferencesService;
            _codexOperations = codexOperations;
            _coverService = coverService;

            var publisherList = TabVM.FiltersVM.PublisherList;
            PublisherOptions = ["", ..publisherList];

            WorkingCopy.LoadCover();
            AuthorList = TabVM.FiltersVM.AuthorList.ToList();
            
            //Apply right checkboxes in AllTags
            foreach (var node in AllTreeNodes)
            {
                node.Expanded = false;
                node.IsChecked = WorkingCopy.Tags.Contains(node.Item);
                if (node.Children.Any(n => WorkingCopy.Tags.Contains(n.Item)))
                {
                    node.Expanded = true;
                }
            }
        }
        
        #region Properties
    
        public CollectionTabVM TabVM { get; }
    
        protected ObservableCollection<CheckableTreeNode<TagViewModel>>? _allTagsAsTreeNodes;
        public ObservableCollection<CheckableTreeNode<TagViewModel>> AllTagsAsTreeNodes => _allTagsAsTreeNodes ??= 
            new(TabVM.CollectionVM.Collection.RootTags
                .Select(TabVM.CollectionVM.GetTagVm)
                .Select(tagVm => new CheckableTreeNode<TagViewModel>(tagVm)));

        protected HashSet<CheckableTreeNode<TagViewModel>> AllTreeNodes => AllTagsAsTreeNodes.Flatten().ToHashSet();
    
        public List<string> PublisherOptions { get; }

        #endregion
        
        #region Properties

        private bool _showLoading = false;
        public bool ShowLoading
        {
            get => _showLoading;
            set => SetProperty(ref _showLoading, value);
        }

        public List<string> AuthorList { get; }
        
        #endregion

        #region Methods and Commands

        protected override void HandleCreateNew(Codex newCodex)
        {
            newCodex.Collection.AllCodices.Add(newCodex);
        }

        protected override void BeforeApply(Codex source, Codex proposal)
        {
            //Nothing to do
        }

        protected override void OnApplied(Codex source)
        {
            source.Collection.Save();
        }

        protected override void Clear()
        {
            base.Clear();
            OnPropertyChanged(nameof(FilePath));
        }

        /// <summary>
        /// Path shown in and typed into the path field. Setting it creates a new snapshot so the
        /// access path and real path always change together.
        /// </summary>
        public string FilePath
        {
            get => WorkingCopy.Sources.File?.RealPath ?? "";
            set
            {
                if (value == FilePath) return;
                WorkingCopy.Sources.File = string.IsNullOrWhiteSpace(value) ? null : new FileSnapshot(value);
                OnPropertyChanged();
            }
        }

        private AsyncRelayCommand? _browsePathCommand;
        public AsyncRelayCommand BrowsePathCommand => _browsePathCommand ??= new(BrowsePath);
        private async Task BrowsePath()
        {
            IStorageFolder? startLocation = null;
            string? directory = Path.GetDirectoryName(WorkingCopy.Sources.File?.RealPath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                startLocation = await _filesService.TryGetFolderFromPathAsync(directory).ConfigureAwait(false);
            }

            try
            {
                var files = await _filesService.OpenFilesAsync(new()
                {
                    SuggestedStartLocation = startLocation,
                    AllowMultiple = false
                });

                if (files.Any())
                {
                    using var file = files.Single();
                    if(file.TryGetLocalPath() is string localPath)
                    {
                        WorkingCopy.Sources.File = new FileSnapshot(localPath);
                    }
                    else
                    {
                        WorkingCopy.Sources.File = null;
                    }
                    OnPropertyChanged(nameof(FilePath));
                }
            }
            finally
            {
                startLocation?.Dispose();
            }
        }

        private AsyncRelayCommand? _browseURLCommand;
        public AsyncRelayCommand BrowseURLCommand => _browseURLCommand ??= new(BrowseURL);
        private async Task BrowseURL()
        {
            if (_codexOperations.CanOpenCodexOnline(WorkingCopy.GetModel()))
            {
                await _codexOperations.OpenCodexOnline(WorkingCopy.GetModel());
            }
        }

        private RelayCommand? _browseISBNCommand;
        public RelayCommand BrowseISBNCommand => _browseISBNCommand ??= new(BrowseISBN);
        private void BrowseISBN()
        {
            string url = $"https://openlibrary.org/search?q={WorkingCopy.Sources.ISBN}&mode=everything";
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }

        private RelayCommand? _tagCheckCommand;
        public RelayCommand TagCheckCommand => _tagCheckCommand ??= new(UpdateTagList);
        private void UpdateTagList()
        {
            WorkingCopy.GetModel().Tags.ReplaceRange(AllTagsAsTreeNodes.Flatten().Where(node => node.IsChecked == true).Select(node => node.Item.GetModel()));
        }

        private AsyncRelayCommand? _quickCreateTagCommand;
        public AsyncRelayCommand QuickCreateTagCommand => _quickCreateTagCommand ??= new(QuickCreateTag);
        public async Task QuickCreateTag()
        {
            //keep track of the count to check if tags were created
            int tagCount = TabVM.CollectionVM.Collection.AllTags.Count;

            TagEditViewModel tagEditVm = _tagEditViewModelFactory.Create(new Tag(), TabVM.CollectionVM, createNew: true);
            await WindowManager.OpenModal(tagEditVm);

            if (TabVM.CollectionVM.Collection.AllTags.Count > tagCount) //new tag was created
            {
                Tag? addedTag = null;
                List<Tag> newTags = TabVM.CollectionVM.Collection.AllTags.Except(AllTreeNodes.Select(node => node.Item.GetModel()) ?? []).ToList();
                if(newTags.Count == 1)
                {
                    addedTag = newTags.Single();
                }


                //recalculate treeview source
                _allTagsAsTreeNodes = null;
                OnPropertyChanged(nameof(AllTagsAsTreeNodes));

                //Apply right checkboxes in AllTags
                foreach (CheckableTreeNode<TagViewModel> t in AllTreeNodes)
                {
                    t.Expanded = false;
                    t.IsChecked = 
                        WorkingCopy.Tags.Contains(t.Item) || //Check tags already assigned
                        t.Item.GetModel() == addedTag; //assign the newly created tag, assuming that's why they created it here
                    if (t.Children.Any(node => WorkingCopy.Tags.Contains(node.Item))) t.Expanded = true;
                }

                UpdateTagList();
            }
        }

        private AsyncRelayCommand? _deleteCodexCommand;
        public AsyncRelayCommand DeleteCodexCommand => _deleteCodexCommand ??= new(DeleteCodex);
        private async Task DeleteCodex()
        {
            if (!_createNew)
            {
                await _codexOperations.DeleteCodex(_source);
            }
            
            CloseAction();
        }

        private AsyncRelayCommand? _fetchCoverCommand;
        public AsyncRelayCommand FetchCoverCommand => _fetchCoverCommand ??= new(FetchCoverAsync);
        private async Task FetchCoverAsync()
        {
            ShowLoading = true;
            //make it so cover always gets overwritten if this case, store old value first
            CodexProperty coverProp = _preferencesService.GetPreferences<Preferences>().ImportableCodexProperties.First(prop => prop.Name == nameof(SourceMetadata.Cover));
            MetadataOverwriteMode curSetting = coverProp.OverwriteMode;
            coverProp.OverwriteMode = MetadataOverwriteMode.Always;
            //get the cover
            try
            {
                await _coverService.FetchAndApplyCover(WorkingCopy.GetModel());
            }
            finally
            {
                //Restore cover preference
                coverProp.OverwriteMode = curSetting;
                ShowLoading = false;
            }
            _source.NotifyCoverChanged();
        }

        private AsyncRelayCommand? _chooseCoverCommand;
        public AsyncRelayCommand ChooseCoverCommand => _chooseCoverCommand ??= new(ChooseCover);
        private async Task ChooseCover()
        {
            var files = await _filesService.OpenFilesAsync(new()
            {
                FileTypeFilter = [FilePickerFileTypes.ImageAll],
            });

            if (files.Any())
            {
                using var file = files.Single();
                await _coverService.ApplyCover(WorkingCopy.GetModel(), file.Path.LocalPath, CancellationToken.None);
                WorkingCopy.LoadCover();
            }
        }

        #endregion

        #region  Drag and Drop
        
        public void OnDragOver(object sender, DragEventArgs e)
        {
            var files = e.DataTransfer.TryGetFiles();
            if (files?.Length == 1
                && FileFormatUtils.IsImageFile(files[0].Path.LocalPath))
            {
                e.DragEffects = DragDropEffects.Copy;
            }
            else
            {
                e.DragEffects = DragDropEffects.None;
            }
        }

        public async void Drop(object sender, DragEventArgs e)
        {
            var files = e.DataTransfer.TryGetFiles();
            if (files?.Length == 1
                && FileFormatUtils.IsImageFile(files[0].Path.LocalPath))
            {
                string path = files[0].Path.LocalPath;
                await _coverService.ApplyCover(WorkingCopy.GetModel(), path, CancellationToken.None);
                WorkingCopy.LoadCover();
            }
        }
        #endregion

        #region IModalViewModel

        public override string WindowTitle => "Edit item properties";
        
        #endregion

        public override void Dispose()
        {
            base.Dispose();
            WorkingCopy.Dispose();
        }
    }

    [Factory]
    public class CodexEditViewModelFactory(
        CodexViewModelFactory codexViewModelFactory,
        TagEditViewModelFactory tagEditViewModelFactory,
        IFilesService filesService,
        IPreferencesService preferencesService,
        ICoverService coverService,
        CodexOperations codexOperations,
        IActiveTabContext activeTabContext)
    {
        public CodexEditViewModel Create(Codex sourceCodex, bool createNew = false, CollectionTabVM? tabVm = null)
            => new(codexViewModelFactory, tagEditViewModelFactory, filesService, preferencesService, coverService, codexOperations, 
                activeTabContext, sourceCodex, createNew, tabVm);
    }
}

