using COMPASS.Infra.Avalonia.Files;
using COMPASS.Infra.IO;
using COMPASS.Infra.Logging;

namespace COMPASS.Windows.Services;

public class IOService(IFilesService filesService, ILogger logger) : IOServiceBase(filesService, logger)
{
    public override void ShowInExplorer(string filePath)
    {
        if (!Path.Exists(filePath))
        {
            throw new FileNotFoundException("File not found", filePath);
        }

        // Explorer hands the request to the already running shell and exits, so there is no
        // process worth keeping a handle on
        ProcessLauncher.StartDetached("explorer.exe", [$"/select,\"{filePath}\""]);
    }
}
