using Avalonia.Threading;
using COMPASS.ApiClients.GitHub;
using COMPASS.Common.Domain;
using COMPASS.Infra.Application;
using COMPASS.Infra.IO;
using COMPASS.Infra.Logging;
using COMPASS.Infra.Notifications;
using COMPASS.Infra.Preferences;
using COMPASS.Infra.Updates;
using COMPASS.Infra.Web;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace COMPASS.macOS.Services
{
    /// <summary>
    /// Updates the app by swapping the .app bundle for the one in the release's update zip.
    /// A running app cannot safely replace itself, so a small shell script does the swap once the app has exited.
    /// </summary>
    public class UpdateService(
        IApplicationService applicationService,
        IIOService ioService,
        ILogger logger,
        IGitHubApiClient gitHubApiClient,
        INotificationService notificationService,
        IPreferencesService preferencesService,
        IWebService webService) : UpdateServiceBase(applicationService, ioService, logger, gitHubApiClient, notificationService, preferencesService, webService)
    {
        protected override string RepoName => Constants.GITHUB_REPO_NAME;

        private const string AppBundleName = "COMPASS.app";

        // Deployment/macos/swap_bundle.sh, embedded in the assembly
        private const string SwapBundleScriptResourceName = "COMPASS.macOS.swap_bundle.sh";

        protected override async Task<bool> AssureUpdateDownloaded(Update update)
        {
            var updateZipAsset = GetUpdateZipAsset(update);
            if (updateZipAsset == null)
            {
                return false;
            }

            var updateZipPath = await AssureAssetDownloaded(updateZipAsset.Value);
            return File.Exists(updateZipPath);
        }

        public override async Task HandleUpdate(Update update)
        {
            string? currentBundlePath = GetRunningAppBundlePath();
            if (currentBundlePath == null || !CanReplaceBundle(currentBundlePath))
            {
                logger.Info($"COMPASS can't update itself from {currentBundlePath ?? Environment.ProcessPath}, pointing the user to the release page");
                await ShowManualUpdateDialog(update, "COMPASS can't update itself from the location it was started from.");
                return;
            }

            var updateZipAsset = GetUpdateZipAsset(update);
            bool downloaded = await AssureUpdateDownloaded(update);
            if (updateZipAsset == null || !downloaded)
            {
                logger.Warn($"No update zip available for v{update.Version}, pointing the user to the release page");
                await ShowManualUpdateDialog(update, "The update could not be downloaded.");
                return;
            }

            string updateZipPath = UpdateManager.GetAssetPath(updateZipAsset.Value);
            string extractionDirectory = Path.Combine(Path.GetDirectoryName(updateZipPath)!, $"COMPASS_{update.Version}");
            string newBundlePath = Path.Combine(extractionDirectory, AppBundleName);

            try
            {
                if (Directory.Exists(extractionDirectory))
                {
                    Directory.Delete(extractionDirectory, true);
                }

                // ditto restores the extended attributes holding the signatures of the .dll files, System.IO.Compression would drop them
                await RunTool("/usr/bin/ditto", "-x", "-k", updateZipPath, extractionDirectory);
                await RunTool("/usr/bin/codesign", "--verify", "--strict", newBundlePath);
            }
            catch (Exception ex)
            {
                logger.Error($"Failed to prepare the update to v{update.Version}", ex);
                await ShowManualUpdateDialog(update, "The downloaded update could not be verified.");
                return;
            }

            string backupBundlePath = Path.Combine(extractionDirectory, "COMPASS.backup.app");
            StartSwapScript(currentBundlePath, newBundlePath, backupBundlePath);

            logger.Info($"Updating to v{update.Version}, restarting COMPASS");
            await Dispatcher.UIThread.InvokeAsync(applicationService.Shutdown);
        }

        private ReleaseAsset? GetUpdateZipAsset(Update update)
        {
            // OS instead of process architecture, so an Intel build running under Rosetta moves to the Apple Silicon build
            string architectureName = RuntimeInformation.OSArchitecture == Architecture.Arm64 ? "AppleSilicon" : "Intel";
            string updateZipName = $"COMPASS_{update.Version}_macOS_{architectureName}_update.zip";
            return update.Assets.FirstOrDefault(asset => asset.AssetName == updateZipName);
        }

        /// <summary>
        /// Path of the .app bundle the app runs from, null when it isn't running from a bundle (e.g. from an IDE)
        /// </summary>
        private static string? GetRunningAppBundlePath()
        {
            // The executable lives in COMPASS.app/Contents/MacOS/
            string? executableDirectory = Path.GetDirectoryName(Environment.ProcessPath);
            string? contentsDirectory = Path.GetDirectoryName(executableDirectory);
            string? bundlePath = Path.GetDirectoryName(contentsDirectory);

            bool isBundle = bundlePath != null && bundlePath.EndsWith(".app", StringComparison.OrdinalIgnoreCase);
            return isBundle ? bundlePath : null;
        }

        /// <summary>
        /// Whether the bundle can be moved, which needs write access to its folder.
        /// Fails for apps started straight from a .dmg or from Downloads (App Translocation runs those from a read-only copy).
        /// </summary>
        private static bool CanReplaceBundle(string bundlePath)
        {
            string? bundleParentDirectory = Path.GetDirectoryName(bundlePath);
            if (bundleParentDirectory == null)
            {
                return false;
            }

            string probeFilePath = Path.Combine(bundleParentDirectory, $".compass-update-probe-{Guid.NewGuid()}");
            try
            {
                File.WriteAllText(probeFilePath, "");
                File.Delete(probeFilePath);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private void StartSwapScript(string currentBundlePath, string newBundlePath, string backupBundlePath)
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = "/bin/sh",
                UseShellExecute = false,
            };
            startInfo.ArgumentList.Add("-c");
            startInfo.ArgumentList.Add(ReadSwapBundleScript());
            startInfo.ArgumentList.Add("compass-update"); // $0 of the script
            startInfo.ArgumentList.Add(Environment.ProcessId.ToString());
            startInfo.ArgumentList.Add(currentBundlePath);
            startInfo.ArgumentList.Add(newBundlePath);
            startInfo.ArgumentList.Add(backupBundlePath);
            Process.Start(startInfo);
        }

        private static string ReadSwapBundleScript()
        {
            using Stream scriptStream = typeof(UpdateService).Assembly.GetManifestResourceStream(SwapBundleScriptResourceName)
                ?? throw new InvalidOperationException($"Embedded resource {SwapBundleScriptResourceName} not found");
            using StreamReader scriptReader = new(scriptStream);
            return scriptReader.ReadToEnd();
        }

        private async Task RunTool(string toolPath, params string[] arguments)
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = toolPath,
                UseShellExecute = false,
                RedirectStandardError = true,
            };
            foreach (string argument in arguments)
            {
                startInfo.ArgumentList.Add(argument);
            }

            using Process toolProcess = Process.Start(startInfo)
                ?? throw new InvalidOperationException($"Failed to start {toolPath}");
            string errorOutput = await toolProcess.StandardError.ReadToEndAsync();
            await toolProcess.WaitForExitAsync();

            if (toolProcess.ExitCode != 0)
            {
                throw new InvalidOperationException($"{toolPath} exited with code {toolProcess.ExitCode}: {errorOutput}");
            }
        }

        private async Task ShowManualUpdateDialog(Update update, string reason)
        {
            var notification = new Notification(
                "Update manually",
                $"{reason} To install COMPASS v{update.Version}, download the .dmg for your Mac from the release page and replace the app in your Applications folder.",
                Severity.Info,
                NotificationAction.Cancel | NotificationAction.Confirm)
            {
                ConfirmText = "Open release page",
                CancelText = "Close"
            };

            await notificationService.ShowDialog(notification).ConfigureAwait(false);

            if (notification.Result == NotificationAction.Confirm && !string.IsNullOrEmpty(update.ReleaseUrl))
            {
                Process.Start(new ProcessStartInfo(update.ReleaseUrl) { UseShellExecute = true });
            }
        }
    }
}
