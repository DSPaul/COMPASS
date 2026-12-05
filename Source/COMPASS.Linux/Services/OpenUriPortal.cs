using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Tmds.DBus.Protocol;

namespace COMPASS.Linux.Services;

/// <summary>
/// Calls the org.freedesktop.portal.OpenURI portal, which lets a sandboxed app ask the host
/// to open things it cannot launch itself, such as the user's file manager.
/// </summary>
internal static class OpenUriPortal
{
    // Linux open() flags, identical on x64 and arm64
    private const int OpenPathOnly = 0x200000;  // O_PATH: a reference to the file, no read access needed
    private const int OpenCloseOnExec = 0x80000; // O_CLOEXEC

    /// <summary>
    /// Opens the folder containing <paramref name="accessPath"/> in the host's file manager and selects it.
    /// Works for both files and folders. The portal receives a file descriptor instead of a path,
    /// so this works for document portal paths too, as long as the sandbox can reach the path.
    /// </summary>
    /// <exception cref="IOException">The path could not be opened.</exception>
    /// <exception cref="DBusExceptionBase">The portal is missing or rejected the request, for example portals older than version 3 of the interface.</exception>
    public static async Task OpenDirectoryAsync(string accessPath)
    {
        using SafeFileHandle pathHandle = OpenPathHandle(accessPath);
        DBusConnection sessionConnection = DBusConnection.Session;

        MessageBuffer request;
        using (MessageWriter writer = sessionConnection.GetMessageWriter())
        {
            writer.WriteMethodCallHeader(
                destination: "org.freedesktop.portal.Desktop",
                path: "/org/freedesktop/portal/desktop",
                @interface: "org.freedesktop.portal.OpenURI",
                member: "OpenDirectory",
                signature: "sha{sv}");
            writer.WriteString(""); // parent window: none, the portal then shows no dialog parented to COMPASS
            writer.WriteHandle(pathHandle);
            ArrayStart options = writer.WriteDictionaryStart();
            writer.WriteDictionaryEnd(options);
            request = writer.CreateMessage();
        }

        // The reply only holds the path of a Request object; the file manager opens on its own
        await sessionConnection.CallMethodAsync(request);
    }

    private static SafeFileHandle OpenPathHandle(string path)
    {
        int fileDescriptor = Open(path, OpenPathOnly | OpenCloseOnExec);
        if (fileDescriptor < 0)
        {
            throw new IOException($"Could not open '{path}' (errno {Marshal.GetLastPInvokeError()})");
        }

        return new SafeFileHandle(fileDescriptor, ownsHandle: true);
    }

    [DllImport("libc", EntryPoint = "open", SetLastError = true)]
    private static extern int Open([MarshalAs(UnmanagedType.LPUTF8Str)] string path, int flags);
}
