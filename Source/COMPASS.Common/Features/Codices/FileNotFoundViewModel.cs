using CommunityToolkit.Mvvm.Input;
using COMPASS.Common.Features.CodexCollections;
using COMPASS.Infra.Avalonia.Files;
using COMPASS.Infra.Avalonia.Modal;
using COMPASS.Infra.DependencyInjection;
using COMPASS.Infra.IO;
using COMPASS.Infra.Logging;
using COMPASS.Common.Domain;
using COMPASS.Infra.Avalonia.Validation;
using Avalonia.Platform.Storage;

namespace COMPASS.Common.Features.Codices
{
    public class FileNotFoundViewModel : ValidatableViewModelBase, IModalViewModel
    {

        private readonly ILogger _logger;
        private readonly IFilesService _filesService;
        private readonly CodexOperations _codexOperations;
        public FileNotFoundViewModel(ILogger logger, IFilesService filesService, CodexOperations codexOperations, Codex codex)
        {
            _logger = logger;
            _filesService = filesService;
            _codexOperations = codexOperations;
            Codex = codex;
        }

        public Codex Codex { get; }
        
        public bool FixedAndOpenedCodex { get; private set; }

        private void MarkAsResolved(bool fixedAndOpenedCodex)
        {
            FixedAndOpenedCodex = fixedAndOpenedCodex;
            CloseAction();
        }
        
        private AsyncRelayCommand? _findFileCommand;
        public AsyncRelayCommand FindFileCommand => _findFileCommand ??= new(FindFile);
        public async Task FindFile()
        {
            var files = await _filesService.OpenFilesAsync();

            if (files.Any())
            {
                using var file = files.Single();

                //find the replaced part of the path
                string? oldPath = Codex.Sources.File?.RealPath;
                string? newPath = file.TryGetLocalPath();

                if (newPath is null)
                {
                    _logger.Warn($"Failed to get local path for file {file.Name}");
                    return;
                }

                //fix the path of this codex
                Codex.Sources.File = new FileSnapshot(newPath);
                int fixedRefs = 1;

                //try to fix the path of all codices in this collection
                var codicesWithBrokenPaths = Codex.Collection.AllCodices
                    .Where(c => c.Sources.HasOfflineSource() && !File.Exists(c.Sources.File.AccessPath))
                    .ToList();

                //only do this if the codex we just fixed was using the real path aka we have direct access to the file system
                if (oldPath != null && Codex.Sources.File.AccessPath == Codex.Sources.File.RealPath)
                {
                    var (toReplace, replacement) = PathUtils.GetDifferingRoot(oldPath, newPath);

                    foreach (var c in codicesWithBrokenPaths)
                    {
                        if (c.Sources.File is { } brokenFile && PathUtils.IsPathInsideDirectory(brokenFile.AccessPath, toReplace))
                        {
                            string possiblePath = Path.Combine(replacement, brokenFile.AccessPath[toReplace.Length..]);
                            if (File.Exists(possiblePath))
                            {
                                c.Sources.File = new FileSnapshot(possiblePath);
                                fixedRefs++;
                            }
                        }
                    }
                }

                string message = $"Fixed {fixedRefs} broken references based on recent manual fix, {codicesWithBrokenPaths.Count - fixedRefs + 1} remaining.";
                _logger.Info(message);
                _logger.Debug(message);

                Codex.Collection.SaveCodices();
                bool opened = await _codexOperations.OpenCodexLocally(Codex);
                MarkAsResolved(opened);
            }
        }

        private RelayCommand? _removePathCommand;
        public RelayCommand RemovePathCommand => _removePathCommand ??= new(RemovePath);
        private void RemovePath()
        {
            Codex.Sources.File = null;
            MarkAsResolved(false);
        }

        private AsyncRelayCommand? _deleteCodexCommand;
        public AsyncRelayCommand DeleteCodexCommand => _deleteCodexCommand ??= new(DeleteCodex);
        private async Task DeleteCodex()
        {
            await _codexOperations.DeleteCodex(Codex);
            MarkAsResolved(false);
        }
        
        private RelayCommand? _doNothingCommand;
        public RelayCommand DoNothingCommand => _doNothingCommand ??= new(DoNothing);
        private void DoNothing()
        {
            MarkAsResolved(false);
        }
        
        public string WindowTitle => "File Not Found";
        public Action CloseAction { get; set; } = () => { };
    }

    [Factory]
    public class FileNotFoundViewModelFactory(ILogger logger, IFilesService filesService, CodexOperations codexOperations)
    {
        public FileNotFoundViewModel Create(Codex codex) => new(logger, filesService, codexOperations, codex);
    }
}
