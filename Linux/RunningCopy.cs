using KillerScan.Services;

namespace KillerScan;

/// <summary>Whether the program on the disk is still the one that runs.</summary>
internal static class RunningCopy
{
    private const string Gone = " (deleted)";
    private static (long Size, DateTime Written)? _image;

    /// <summary>Notes the AppImage file this copy runs from, as it is when the app opens. The program itself is in the folder the
    /// AppImage mounted, which stays as it was when another window's update puts a new file in place.</summary>
    internal static void Remember() => _image = Image();

    private static (long Size, DateTime Written)? Image() =>
        LinuxUpdate.AppImage() is { } path && new FileInfo(path) is { Exists: true } file ? (file.Length, file.LastWriteTimeUtc) : null;

    /// <summary>An upgrade of the package, a newer folder copy unpacked over this one or another window's AppImage update has put
    /// another program where this one came from.</summary>
    internal static bool IsReplaced()
    {
        if (_image is { } opened && Image() is { } now && now != opened) return true;
        try { return IsReplaced(File.ResolveLinkTarget("/proc/self/exe", returnFinalTarget: false)?.FullName, File.Exists); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return false; }
    }

    /// <param name="link">Where the kernel says that the running program is. A program that was replaced has "(deleted)" behind its path.</param>
    /// <param name="exists">Whether a file is there. Without one, the app was uninstalled, and there's nothing to open again.</param>
    internal static bool IsReplaced(string? link, Func<string, bool> exists) =>
        link?.EndsWith(Gone, StringComparison.Ordinal) == true && exists(link[..^Gone.Length]);
}
