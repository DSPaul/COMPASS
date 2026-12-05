using COMPASS.Infra.Application;
using COMPASS.Infra.Avalonia.Files;
using COMPASS.Infra.IO;
using COMPASS.Infra.Logging;

namespace COMPASS.Linux.Services;

public class IOService : IOServiceBase
{
    private readonly ILogger _logger;

    public IOService(IFilesService filesService, ILogger logger) : base(filesService, logger)
    {
        _logger = logger;
    }

    public override void ShowInExplorer(string filePath)
    {
        if (!Path.Exists(filePath))
        {
            throw new FileNotFoundException("File not found", filePath);
        }

        if (SandboxEnvironment.IsSandboxed)
        {
            // No file manager is installed inside the sandbox, and paths in it can mean nothing on the host.
            // The portal call is asynchronous; the interface stays synchronous because callers never wait on it.
            _ = ShowWithPortalAsync(filePath);
            return;
        }

        ShowWithInstalledFileManager(filePath);
    }

    private async Task ShowWithPortalAsync(string filePath)
    {
        try
        {
            await OpenUriPortal.OpenDirectoryAsync(filePath);
        }
        catch (Exception ex)
        {
            _logger.Warn($"Could not show {filePath} in the file manager", ex);
        }
    }

    private void ShowWithInstalledFileManager(string filePath)
    {
        string? directory = Path.GetDirectoryName(filePath);

        // Try common Linux file managers in order of preference
        List<(string Command, string[] Arguments)> fileManagerAttempts =
        [
            // Nautilus (GNOME) - has good select support
            ("nautilus", ["--select", filePath]),

            // Dolphin (KDE) - select support
            ("dolphin", ["--select", filePath]),

            // Nemo (Cinnamon) - select support
            ("nemo", [filePath]),

            // Try just opening the directory with various managers
            ("nautilus", [directory ?? string.Empty]),
            ("dolphin", [directory ?? string.Empty]),
            ("nemo", [directory ?? string.Empty]),
            ("thunar", [directory ?? string.Empty]),
            ("pcmanfm", [directory ?? string.Empty]),
            ("caja", [directory ?? string.Empty]),

            // Final fallback: xdg-open
            ("xdg-open", [directory ?? string.Empty])
        ];

        foreach ((string command, string[] arguments) in fileManagerAttempts)
        {
            string? executablePath = PathUtils.FindExecutableOnPath(command);
            if (executablePath is null) continue;

            try
            {
                // The file manager keeps running long after COMPASS hands over
                ProcessLauncher.StartDetached(executablePath, arguments);
                return;
            }
            catch (Exception ex)
            {
                _logger.Debug($"Could not hand {filePath} over to {command}, trying the next file manager", ex);
            }
        }
    }
}
