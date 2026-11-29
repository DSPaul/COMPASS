using COMPASS.Infra.Avalonia.Files;
using COMPASS.Infra.IO;
using COMPASS.Infra.Logging;

namespace COMPASS.macOS.Services;

public class IOService(IFilesService filesService, ILogger logger) : IOServiceBase(filesService, logger)
{
    public override void ShowInExplorer(string filePath)
    {
        if (!Path.Exists(filePath))
        {
            throw new FileNotFoundException("File not found", filePath);
        }

        // 'open -R' reveals the item in Finder and selects it
        ProcessLauncher.StartDetached("open", ["-R", filePath]);
    }
}
