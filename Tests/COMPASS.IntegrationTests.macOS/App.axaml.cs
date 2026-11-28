using Avalonia;
using Avalonia.Markup.Xaml;


namespace COMPASS.IntegrationTests.macOS;

public class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);
}