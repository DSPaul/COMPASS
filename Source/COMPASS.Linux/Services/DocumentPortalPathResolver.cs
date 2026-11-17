using System.Collections.Concurrent;
using System.Text;
using System.Text.RegularExpressions;
using Tmds.DBus.Protocol;

namespace COMPASS.Linux.Services;

/// <summary>
/// Translates document portal paths (/run/user/{uid}/doc/{docId}/...) back to the real host path
/// using org.freedesktop.portal.Documents.GetHostPaths.
/// </summary>
public static class DocumentPortalPathResolver
{
    // /run/user/{uid}/doc/{docId}/{exportedName}[/rest/of/path] or /run/flatpak/doc/...
    private static readonly Regex DocumentPortalPathPattern =
        new(@"^/run/(?:user/\d+|flatpak)/doc/(?<docId>[^/]+)/[^/]+(?:/(?<remainder>.*))?$", RegexOptions.Compiled);

    private static readonly ConcurrentDictionary<string, string> HostPathsByDocId = new();

    public static async Task<string> GetHostPathAsync(string accessPath)
    {
        Match portalPathMatch = DocumentPortalPathPattern.Match(accessPath);
        if (!portalPathMatch.Success) return accessPath;

        string docId = portalPathMatch.Groups["docId"].Value;
        string remainder = portalPathMatch.Groups["remainder"].Value;

        if (!HostPathsByDocId.TryGetValue(docId, out string? documentHostPath))
        {
            var hostPathsByDocId = await QueryHostPathsAsync([docId]);
            if (!hostPathsByDocId.TryGetValue(docId, out documentHostPath)) return accessPath;
            HostPathsByDocId[docId] = documentHostPath;
        }

        return remainder.Length == 0 ? documentHostPath : Path.Combine(documentHostPath, remainder);
    }

    private static async Task<Dictionary<string, string>> QueryHostPathsAsync(IReadOnlyList<string> docIds)
    {
        using var connection = new DBusConnection(DBusAddress.Session!);
        await connection.ConnectAsync();

        MessageBuffer request;
        using (var writer = connection.GetMessageWriter())
        {
            writer.WriteMethodCallHeader(
                destination: "org.freedesktop.portal.Documents",
                path: "/org/freedesktop/portal/documents",
                @interface: "org.freedesktop.portal.Documents",
                member: "GetHostPaths",
                signature: "as");
            writer.WriteArray(docIds.ToArray());
            request = writer.CreateMessage();
        }

        // Reply signature: a{say} -> doc id to null-terminated byte string path
        return await connection.CallMethodAsync(request, static (Message reply, object? _) =>
        {
            var replyReader = reply.GetBodyReader();
            Dictionary<string, string> hostPathsByDocId = new();
            ArrayEnd dictEnd = replyReader.ReadArrayStart(DBusType.DictEntry);
            while (replyReader.HasNext(dictEnd))
            {
                replyReader.AlignStruct();
                string docId = replyReader.ReadString();
                byte[] hostPathBytes = replyReader.ReadArrayOfByte();
                hostPathsByDocId[docId] = Encoding.UTF8.GetString(hostPathBytes).TrimEnd('\0');
            }
            return hostPathsByDocId;
        }, null);
    }
}
