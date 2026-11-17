namespace COMPASS.Infra.Application;

/// <summary>
/// Identifies supported Linux packaging sandboxes. This is a UI policy hint, not a
/// filesystem permission check: individual paths may still be accessible.
/// </summary>
public static class SandboxEnvironment
{
    public static bool IsSandboxed { get; } = DetectSandbox();

    public static bool AllowsDirectPathEntry => !IsSandboxed;

    internal static bool DetectSandbox()
    {
        bool isLinux = OperatingSystem.IsLinux();
        string? flatpakId = Environment.GetEnvironmentVariable("FLATPAK_ID");
        bool flatpakInfoExists = File.Exists("/.flatpak-info");
        string? snapDirectory = Environment.GetEnvironmentVariable("SNAP");

        return isLinux && (flatpakInfoExists || !string.IsNullOrWhiteSpace(flatpakId) || !string.IsNullOrWhiteSpace(snapDirectory));
    }
}
