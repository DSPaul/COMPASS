using COMPASS.ApiClients.GitHub;
using COMPASS.Infra.Application;
using COMPASS.Infra.IO;
using COMPASS.Infra.Logging;
using COMPASS.Infra.Notifications;
using COMPASS.Infra.Preferences;
using COMPASS.Infra.Resilience;
using COMPASS.Infra.Web;
using NuGet.Versioning;

namespace COMPASS.Infra.Updates
{
    public abstract class UpdateServiceBase(
        IApplicationService applicationService,
        IIOService ioService,
        ILogger logger,
        IGitHubApiClient gitHubApiClient,
        INotificationService notificationService,
        IPreferencesService preferencesService,
        IWebService webService) : IUpdateService
    {
        protected abstract string RepoName { get; }

        //Expose these services to subclasses for use in their implementations of HandleUpdate
        protected ILogger Logger { get; } = logger;
        protected INotificationService NotificationService { get; } = notificationService;
        protected IApplicationService ApplicationService { get; } = applicationService;

        #region IUpdateService Implementation

        public abstract Task HandleUpdate (Update update);

        public async Task<List<Update>> CheckForUpdates(bool includePrerelease)
        {
            var releases = await gitHubApiClient.GetReleasesAsync(RepoName).ConfigureAwait(false);

            SemanticVersion currentVersion = SemanticVersion.Parse(ApplicationService.Version);

            List<Update> updates = [];

            foreach (var release in releases)
            {
                var tagName = release.TagName.TrimStart('v');
                if (SemanticVersion.TryParse(tagName, out var version) && 
                    version > currentVersion && 
                    (includePrerelease || !version.IsPrerelease))
                {
                    var update = new Update(version, release.HtmlUrl, release.Body);
                    foreach (var asset in release.Assets)
                    {
                        update.Assets.Add(new ReleaseAsset(asset.Name, asset.BrowserDownloadUrl, asset.Checksum, asset.Size));
                    }

                    updates.Add(update);
                }
            }

            return updates;
        }

        public async Task OnUpdatesFound(IList<Update> updates)
        {
            if (updates.Count == 0)
            {
                return;
            }

            var latest = updates.OrderByDescending(u => u.Version).First();
            var notifiedUpdates = preferencesService.GetPreferences<UpdatePreferences>().NotifiedUpdates;

            //download required assets in the background first for a smoother user experience
            //TODO might want to add some progress tracking here for larger updates
            await AssureUpdateDownloaded(latest);

            if(notifiedUpdates.Contains(latest.Version.ToString()))
            {
                return;
            }

            string changelog = string.Join("\n",
                updates.OrderByDescending(u => u.Version)
                       .Select(u => $"# v{u.Version} - {u.ReleaseNote.Trim("#")}"));

            var notification = new Notification(
                "Update Available",
                $"Version v{latest.Version} is available.",
                Severity.Info,
                NotificationAction.Cancel | NotificationAction.Confirm)
            {
                ConfirmText = "Update",
                CancelText = "Not now",
                Details = changelog
            };

            await NotificationService.ShowDialog(notification).ConfigureAwait(false);
            foreach(var update in updates)
            {
                notifiedUpdates.Add(update.Version.ToString());
            }

            if(notification.Result == NotificationAction.Confirm)
            {
                await HandleUpdate(latest);
            }
        }

        #endregion

        protected abstract Task<bool> AssureUpdateDownloaded(Update update);

        protected async Task<string?> AssureAssetDownloaded(ReleaseAsset asset)
        {
            string assetPath = UpdateManager.GetAssetPath(asset);

            bool downloaded = File.Exists(assetPath);
            if (!downloaded)
            {
                downloaded = await DownloadReleaseAsset(asset, assetPath);
            }

            return downloaded ? assetPath : null;
        }

        protected async Task<bool> DownloadReleaseAsset(ReleaseAsset asset, string targetPath)
        {
            byte[] assetData = [];

            //cut off sha256:... prefix
            string checkSum = asset.Checksum.Split(":").Last();

            ioService.EnsureDirectoryExists(targetPath);
            try
            {
                await ResilienceUtils.RetryAsync(3, async ct =>
                {
                    assetData = await webService.DownloadFileAsync(asset.DownloadUrl, cancellationToken: ct);
                    if (!UpdateManager.IsChecksumCorrect(assetData, checkSum))
                    {
                        throw new Exception($"File {asset.AssetName} failed to download properly, checksum was not correct");
                    }
                });
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to download asset {asset.AssetName}", ex);
                return false;
            }

            await File.WriteAllBytesAsync(targetPath, assetData);
            return true;
        }

        protected async Task InstallReleaseAsset(ReleaseAsset asset, params string[] args)
        {
            string? downloadPath = await AssureAssetDownloaded(asset);
            if (File.Exists(downloadPath))
            {
                //Use shell execution so Windows can show the UAC prompt for the installer,
                //then release the process handle before shutting down COMPASS.
                ProcessLauncher.StartWithShell(downloadPath, args);
                ApplicationService.Shutdown();
            }
            else
            {
                var notification = new Notification(
                    "Update Failed",
                    $"Failed to download the update {asset.AssetName}. Please try again later.",
                    Severity.Error,
                    NotificationAction.Confirm);
                NotificationService.Notify(notification);
            }
        }
    }
}
