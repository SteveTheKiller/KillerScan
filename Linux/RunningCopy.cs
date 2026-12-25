namespace KillerScan;

/// <summary>Whether the program on the disk is still the one that runs.</summary>
internal static class RunningCopy
{
    private const string Gone = " (deleted)";

    /// <summary>An upgrade of the package, or a newer folder copy unpacked over this one, has put another program where this one came from.</summary>
    internal static bool IsReplaced()
    {
        try { return IsReplaced(File.ResolveLinkTarget("/proc/self/exe", returnFinalTarget: false)?.FullName, File.Exists); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return false; }
    }

    /// <param name="link">Where the kernel says that the running program is. A program that was replaced has "(deleted)" behind its path.</param>
    /// <param name="exists">Whether a file is there. Without one, the app was uninstalled, and there's nothing to open again.</param>
    internal static bool IsReplaced(string? link, Func<string, bool> exists) =>
        link?.EndsWith(Gone, StringComparison.Ordinal) == true && exists(link[..^Gone.Length]);
}
