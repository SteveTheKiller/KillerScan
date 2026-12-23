using System.Security.Cryptography;
using System.Text;

namespace KillerScan.Services;

/// <summary>
/// The menu entry a copy run from a folder or an AppImage keeps in the person's applications folder. The desktop finds the
/// right-click list on the dock or taskbar icon, and the icon itself, through such an entry. This one is the packages' own
/// (Linux/Package/KillerScan.desktop), hidden from the menu and pointed at this copy.
/// </summary>
internal static class MenuEntry
{
    private const string Name = "KillerScan.desktop", Packaged = "\nExec=/opt/KillerScan/KillerScan";
    private const string Head = "[Desktop Entry]\n", Check = "X-KillerScan-Check=", Icon = "X-KillerScan-Icon=";

    /// <summary>A path as the entry's command line reads it. A plain one needs no quotes; inside quotes these four still mean something.</summary>
    internal static string Quoted(string path) => path.All(c => char.IsLetterOrDigit(c) || "/._-+,:@%".Contains(c)) ? path
        : "\"" + string.Concat(path.Select(c => c is '\\' or '"' or '`' or '$' ? "\\" + c : c.ToString())) + "\"";

    /// <summary>This copy's entry.</summary>
    /// <param name="packaged">The packages' entry.</param>
    /// <param name="command">What starts this copy, already quoted.</param>
    /// <param name="icon">The picture that goes with it. The entry says which one it was, so another version knows it from the person's own.</param>
    internal static string Text(string packaged, string command, byte[] icon)
    {
        // The file format reads each backslash twice, and % starts a field.
        string exec = command.Replace("\\", "\\\\").Replace("%", "%%");
        string text = packaged.Replace("\r\n", "\n").Replace(Packaged, "\nExec=" + exec)
            .Replace(Head, $"{Head}NoDisplay=true\n{Icon}{Sum(icon)}\n");
        return text.Replace(Head, $"{Head}{Check}{Sum(Encoding.UTF8.GetBytes(text))}\n");
    }

    /// <summary>Writes this copy's entry and its icon, or brings the entry up to date after the copy moved or its list changed. It goes once a
    /// package has its own, whose place in the menu it would take. An entry the person made or changed is left alone.</summary>
    /// <param name="home">The person's data folder.</param>
    /// <param name="shared">The system's data folders. Some desktops name the person's own among them.</param>
    internal static void Keep(string home, IEnumerable<string> shared, string packaged, string command, byte[] icon)
    {
        string folder = Path.Combine(home, "applications"), own = Path.Combine(folder, Name);
        string pictures = Path.Combine(home, "icons", "hicolor", "256x256", "apps"), picture = Path.Combine(pictures, "killerscan.png");
        try
        {
            string? written = File.Exists(own) ? File.ReadAllText(own) : null;
            if (written != null && !Ours(written)) return;
            if (shared.Any(dir => Path.TrimEndingDirectorySeparator(dir) != Path.TrimEndingDirectorySeparator(home) && File.Exists(Path.Combine(dir, "applications", Name))))
            {
                if (written == null) return;
                File.Delete(own);
                if (Wrote(picture, written, icon)) File.Delete(picture);
                return;
            }
            // The icon goes first, so it's there when the desktop reads the entry.
            byte[] there = icon;   // the entry names an older icon that can't be replaced, so a later start still knows it
            try
            {
                if (!File.Exists(picture) || (Wrote(picture, written, icon) && !(there = File.ReadAllBytes(picture)).AsSpan().SequenceEqual(icon)))
                {
                    Directory.CreateDirectory(pictures);
                    Put(picture, icon);
                    there = icon;
                    // GNOME looks for new icons only when the theme's own folder has changed, and shows a gear until then.
                    Directory.SetLastWriteTimeUtc(Path.Combine(home, "icons", "hicolor"), DateTime.UtcNow);
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { /* The list works without it. */ }
            string entry = Text(packaged, command, there);
            if (written == entry) return;
            Directory.CreateDirectory(folder);
            // Deleted first, because Plasma misses an entry that is written over or moved over.
            File.Delete(own);
            // A disk that fills up leaves no part of it, which a later start would take for the person's own.
            try { File.WriteAllText(own, entry); }
            catch { File.Delete(own); throw; }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
    }

    // Written beside the icon and moved, so a full disk leaves the older one whole.
    private static void Put(string picture, byte[] icon)
    {
        string part = picture + ".part";
        try
        {
            File.WriteAllBytes(part, icon);
            File.Move(part, picture, overwrite: true);
        }
        catch { File.Delete(part); throw; }
    }

    // Whether the icon is one KillerScan put there: this version's, or the one the entry was written with.
    private static bool Wrote(string picture, string? written, byte[] icon) => File.Exists(picture) && Sum(File.ReadAllBytes(picture)) is var sum
        && (sum == Sum(icon) || written?.Contains($"\n{Icon}{sum}\n") == true);

    // An entry carries the sum of its own text, so one the person changed no longer matches.
    private static bool Ours(string written) => written.Split('\n').FirstOrDefault(line => line.StartsWith(Check, StringComparison.Ordinal)) is { } check
        && check == Check + Sum(Encoding.UTF8.GetBytes(written.Replace(check + "\n", "")));

    private static string Sum(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes))[..16];
}
