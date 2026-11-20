using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using COMPASS.Infra.IO;

namespace COMPASS.Linux.Services;

/// <summary>
/// Reads the Documents portal's host-path attribute. This is the filesystem
/// equivalent of GetHostPaths and also handles files inside exported folders.
/// </summary>
public class DocumentPortalPathResolver : PathResolver
{
    private const string HostPathAttribute = "user.document-portal.host-path";
    private const int MaximumAttributeSize = 65536;

    private static readonly Regex DocumentPortalPathPattern = new(
        @"^/run/(?:user/\d+|flatpak)/doc/(?:by-app/[^/]+/)?[^/]+/[^/]+(?:/.*)?$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public override string GetRealPath(string accessPath)
    {
        if (string.IsNullOrEmpty(accessPath)) return accessPath;
        if (!DocumentPortalPathPattern.IsMatch(accessPath)) return accessPath;

        // Do not cache: a file may move on the host while its portal access path
        // remains unchanged. Missing attributes/permissions/old portals fall back.
        nint attributeSize = GetExtendedAttribute(accessPath, HostPathAttribute, null, 0);
        if (attributeSize <= 0 || attributeSize > MaximumAttributeSize) return accessPath;

        byte[] hostPathBytes = new byte[(int)attributeSize];
        nint bytesRead = GetExtendedAttribute(accessPath, HostPathAttribute, hostPathBytes, (nuint)hostPathBytes.Length);
        if (bytesRead <= 0 || bytesRead > hostPathBytes.Length) return accessPath;

        string hostPath = Encoding.UTF8.GetString(hostPathBytes, 0, (int)bytesRead).TrimEnd('\0');
        return hostPath.StartsWith('/') && !hostPath.Contains('\0') ? hostPath : accessPath;
    }

    [DllImport("libc", EntryPoint = "getxattr", SetLastError = true)]
    private static extern nint GetExtendedAttribute(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string path,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string attributeName,
        [Out] byte[]? attributeValue,
        nuint attributeSize);
}
