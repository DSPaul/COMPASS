using COMPASS.ApiClients.GitHub;
using COMPASS.Infra.Application;
using COMPASS.Infra.IO;
using COMPASS.Infra.Logging;
using COMPASS.Infra.Notifications;
using COMPASS.Infra.Preferences;
using COMPASS.Infra.Updates;
using COMPASS.Infra.Web;
using System.Diagnostics;
using COMPASS.Common.Domain;

namespace COMPASS.macOS.Services
{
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

        //TODO: Decide how updates are installed on macOS (e.g. download the matching .dmg and open it).
        //For now the user is sent to the release page to download the new version manually.
        protected override Task<bool> AssureUpdateDownloaded(Update update) => Task.FromResult(true); //nothing to download

        public override async Task HandleUpdate(Update update)
        {
            var notification = new Notification(
                "Update available",
                $"To install COMPASS v{update.Version}, download the .dmg for your Mac from the release page and replace the app in your Applications folder.",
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
