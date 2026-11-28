using COMPASS.Infra.IO;
using MarkView.Avalonia;

namespace COMPASS.Infra.Avalonia.Markdown
{
    /// <summary>
    /// Registers a class handler so every <see cref="MarkdownViewer"/> opens absolute links in the default browser.
    /// </summary>
    public static class MarkdownViewerLinkHandler
    {
        private static bool _registered;

        public static void EnsureRegistered()
        {
            if (_registered)
            {
                return;
            }
            _registered = true;

            MarkdownViewer.LinkClickedEvent.AddClassHandler<MarkdownViewer>((_, e) =>
            {
                ProcessLauncher.TryOpenUrl(e.Url);
            });
        }
    }
}
