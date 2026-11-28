namespace COMPASS.Infra.IO;

public interface IApplicationDataService
{
    /// <summary>
    /// Fixed, machine-local directory for app-managed data: redirect file, logs, thumbnails, installers.
    /// Never redirected and never synced.
    /// On macOS, ApplicationData and LocalApplicationData are the same folder, so the app data uses the bundle id
    /// as folder name to keep it apart from the user data, which can be moved or wiped as a whole.
    /// </summary>
    public static readonly string ApplicationDataPath =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            OperatingSystem.IsMacOS() ? Directories.MACOS_BUNDLE_ID : Directories.ROOT);

    string UserDataPath { get; set; }

    /// <summary>
    /// One-time migration from v1 data location (roaming with env variable) to v2 location (local with redirect file).
    /// </summary>
    void MigrateFromV1();

    /// <summary>
    /// Whether the user data path already contains at least one collection
    /// </summary>
    bool HasExistingUserData();

    /// <summary>
    /// Updates the base data path
    /// </summary>
    /// <param name="newPath"></param>
    /// <returns></returns>
    Task<bool> UpdateUserDataPath(string newPath);

    /// <summary>
    /// Updates the base data path
    /// </summary>
    /// <param name="newPath"></param>
    /// <returns></returns>
    Task<bool> ResetUserDataPath();

    /// <summary>
    /// If the existing root directory is inaccessible for any reason, prompt the user to pick another one
    /// </summary>
    /// <param name="msg"></param>
    /// <returns></returns>
    Task RequireNewUserDataLocation(string msg);
}
