namespace COMPASS.Infra.IO;

/// <summary>
/// Default for platforms where access paths already represent host paths.
/// </summary>
public class PathResolver : IPathResolver
{
    public virtual string GetRealPath(string accessPath) => accessPath;
}
