using Avalonia;
using Avalonia.Headless;

[assembly: AvaloniaTestApplication(typeof(COMPASS.IntegrationTests.macOS.TestAppBuilder))]

namespace COMPASS.IntegrationTests.macOS;

public class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions());
}