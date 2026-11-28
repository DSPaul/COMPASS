using COMPASS.Infra.Avalonia.Files;
using COMPASS.Infra.Logging;
using System.Diagnostics;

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
        var startInfo = new ProcessStartInfo
        {
            FileName = "open",
            UseShellExecute = false,
        };
        startInfo.ArgumentList.Add("-R");
        startInfo.ArgumentList.Add(filePath);
        Process.Start(startInfo);
    }
}
