using Avalonia.Input;

namespace COMPASS.Infra.Avalonia.Input;

public static class PlatformKeyModifiers
{
    /// <summary>
    /// The modifier used for shortcuts on this platform: Command (⌘) on macOS, Control elsewhere
    /// </summary>
    public static KeyModifiers Command => OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;
}
