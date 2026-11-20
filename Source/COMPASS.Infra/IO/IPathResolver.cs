namespace COMPASS.Infra.IO;

public interface IPathResolver
{
    /// <summary>
    /// Returns the host path for sandbox proxies, or the original path otherwise. 
    /// The returned host path does not grant filesystem access.
    /// Continue using the original access path to read or write files.
    /// </summary>
    string GetRealPath(string accessPath);
}
