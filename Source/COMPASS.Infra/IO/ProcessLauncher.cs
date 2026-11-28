using COMPASS.Infra.Logging;
using System.Collections.Generic;
using System.Diagnostics;

namespace COMPASS.Infra.IO;

/// <summary>
/// Launches external programs and shell targets (URLs, files, folders) without leaving
/// undisposed <see cref="Process"/> handles behind.
/// </summary>
public static class ProcessLauncher
{
    /// <summary>
    /// Starts a program and releases the handle immediately. The started process keeps running
    /// independently, so the caller cannot inspect or wait for it.
    /// Unlike <see cref="Process.Start(ProcessStartInfo)"/>, this leaves no <see cref="Process"/>
    /// object for the caller to forget to dispose.
    /// </summary>
    /// <returns>The process id of the started process.</returns>
    public static int StartDetached(string fileName, IEnumerable<string> arguments)
        => Process.StartAndForget(fileName, arguments);

    /// <summary>
    /// Starts a program through the operating system shell, then immediately releases the process
    /// handle. Use this when shell behavior such as Windows elevation is required.
    /// </summary>
    /// <param name="fileName">Executable path to launch.</param>
    /// <param name="arguments">Command-line arguments passed to the target executable.</param>
    public static void StartWithShell(string fileName, IEnumerable<string> arguments)
    {
        ProcessStartInfo startInfo = new(fileName)
        {
            UseShellExecute = true
        };

        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using Process? process = Process.Start(startInfo);
    }

    /// <summary>
    /// Opens a file, folder or URL with the operating system's default handler.
    /// </summary>
    /// <returns><c>true</c> when the shell accepted the request, <c>false</c> when it threw.</returns>
    public static bool TryOpenWithShell(string target, ILogger? logger = null)
    {
        if (string.IsNullOrWhiteSpace(target))
        {
            logger?.Warn("Cannot open an empty target");
            return false;
        }

        try
        {
            // StartAndForget rejects UseShellExecute, so this launch keeps a Process we have to release
            using Process? process = Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
            return true;
        }
        catch (Exception ex)
        {
            logger?.Warn($"Failed to open '{target}' with the default application", ex);
            return false;
        }
    }

    /// <summary>
    /// Opens a web address in the default browser. Anything that is not an absolute URL is
    /// rejected before the shell is asked to handle it.
    /// </summary>
    /// <returns><c>true</c> when the shell accepted the request, <c>false</c> when the URL is invalid or the shell threw.</returns>
    public static bool TryOpenUrl(string url, ILogger? logger = null)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? address))
        {
            logger?.Warn($"Cannot open '{url}': it is not an absolute URL");
            return false;
        }

        return TryOpenWithShell(address.AbsoluteUri, logger);
    }
}
