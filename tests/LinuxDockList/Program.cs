using System.Xml.Linq;
using KillerScan.Services;

// The right-click list on KillerScan's dock or taskbar icon on Linux: the packages' menu entry (Linux/Package/KillerScan.desktop)
// and the one a copy run from a folder or an AppImage writes for itself (Linux/MenuEntry.cs). It opens no window.
//   dotnet run --project tests/LinuxDockList/LinuxDockList.csproj --artifacts-path <scratch> -- <repository> [<empty folder on a disk of about 1 MB, for the full disk checks>]
internal static class Program
{
    private static int _failed;

    // Each action, the words the window has for it, and what it runs.
    private static readonly (string Id, string Text, string Arguments)[] Actions =
    [
        ("scan", "Str_Btn_Scan", "--uiscan"),
        ("keep-alive", "Str_View_KeepAlive", "--show keep-alive"),
        ("history", "Str_History_Title", "--show history"),
        ("speed", "Str_TT_SpeedTest", "--show speed"),
    ];

    private static int Main(string[] args)
    {
        string repository = args[0], packaged = File.ReadAllText(Path.Combine(repository, "Linux", "Package", "KillerScan.desktop")).Replace("\r\n", "\n");
        var groups = Groups(packaged);
        Say("the packages list every action, in order", groups["Desktop Entry"].GetValueOrDefault("Actions") == string.Concat(Actions.Select(a => a.Id + ";")));
        Say("and hold no other group", groups.Count == Actions.Length + 1);
        var files = Directory.GetFiles(Path.Combine(repository, "Strings"), "*.xaml");
        foreach (var (id, text, arguments) in Actions)
        {
            var group = groups.GetValueOrDefault("Desktop Action " + id) ?? [];
            Say($"{id} runs its command", group.GetValueOrDefault("Exec") == "/opt/KillerScan/KillerScan " + arguments);
            Say($"{id} has an icon", group.GetValueOrDefault("Icon") is { Length: > 0 });
            // A desktop shows Name where the file has nothing for its language, as with a product name.
            var wrong = files.Where(file => (group.GetValueOrDefault(NameKey(file)) ?? group.GetValueOrDefault("Name")) != Words(file, text)).Select(Path.GetFileNameWithoutExtension).ToList();
            Say($"{id} is named as in the window in all {files.Length} languages {string.Join(", ", wrong)}", files.Length > 20 && wrong.Count == 0);
        }
        if (_failed > 0) return 1;   // the rest reads the list

        // What a folder copy writes: the same list, starting itself, and hidden from the menu.
        byte[] icon = [1, 2, 3];
        string Text(string from, string command) => MenuEntry.Text(from, command, icon);
        string own = Text(packaged, "/home/me/KillerScan/KillerScan");
        var mine = Groups(own);
        Say("a folder copy's entry stays out of the menu", mine["Desktop Entry"].GetValueOrDefault("NoDisplay") == "true");
        Say("it opens this copy", mine["Desktop Entry"]["Exec"] == "/home/me/KillerScan/KillerScan");
        Say("its window finds it", mine["Desktop Entry"]["StartupWMClass"] == "KillerScan" && mine["Desktop Entry"]["Icon"] == "killerscan");
        Say("its list is the packages'", mine["Desktop Entry"]["Actions"] == groups["Desktop Entry"]["Actions"] && Actions.All(a =>
            mine["Desktop Action " + a.Id]["Exec"] == "/home/me/KillerScan/KillerScan " + a.Arguments
            && mine["Desktop Action " + a.Id].Where(line => line.Key != "Exec").SequenceEqual(groups["Desktop Action " + a.Id].Where(line => line.Key != "Exec"))));
        Say("and starts nothing in /opt", !own.Contains("/opt/"));
        // The format reads \\ as one backslash before it reads the quotes, and there a backslash or a $ needs one more in front.
        Say("a path with spaces, a percent sign, a dollar sign or a backslash is written as the format reads it",
            Groups(Text(packaged, MenuEntry.Quoted("/a\\b/my 100%/$k")))["Desktop Action history"]["Exec"] == "\"/a\\\\\\\\b/my 100%%/\\\\$k\" --show history");

        string work = Path.Combine(Path.GetTempPath(), "KillerScan-dock-" + Guid.NewGuid().ToString("N"));
        string home = Path.Combine(work, "home"), system = Path.Combine(work, "system"), file = Path.Combine(home, "applications", "KillerScan.desktop");
        string package = Path.Combine(system, "applications", "KillerScan.desktop");
        string picture = Path.Combine(home, "icons", "hicolor", "256x256", "apps", "killerscan.png");
        byte[] other = [4, 5];
        bool Has(byte[] bytes) => File.Exists(picture) && File.ReadAllBytes(picture).SequenceEqual(bytes);
        string Read() => File.Exists(file) ? File.ReadAllText(file) : "";
        // Some desktops name the person's own folder among the system's too.
        void Keep(string command) => MenuEntry.Keep(home, [home + "/", system], packaged, command, icon);
        void Put(string text) { Directory.CreateDirectory(Path.GetDirectoryName(file)!); File.WriteAllText(file, text); }
        void Clear() { if (Directory.Exists(home)) Directory.Delete(home, true); }
        try
        {
            Keep("/new/KillerScan");
            Say("a first start writes the entry", Read() == Text(packaged, "/new/KillerScan"));
            Say("and the icon it names", groups["Desktop Entry"]["Icon"] == "killerscan" && Has(icon));
            Keep("/new/KillerScan");
            Say("a second start leaves both", Read() == Text(packaged, "/new/KillerScan") && Has(icon));
            if (File.Exists(picture)) File.Delete(picture);
            // GNOME looks for new icons only when the theme's own folder has changed, and shows a gear until then.
            string theme = Path.Combine(home, "icons", "hicolor");
            var before2020 = new DateTime(2019, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            Directory.SetLastWriteTimeUtc(theme, before2020);
            Keep("/new/KillerScan");
            Say("an entry with no icon gets it", Has(icon));
            Say("in a way GNOME notices", Directory.GetLastWriteTimeUtc(theme) > before2020);
            // Plasma reads the entries again when one is deleted or made, and misses one that is written over or moved over.
            string folder = Path.GetDirectoryName(file)!;
            var seen = new System.Collections.Concurrent.ConcurrentQueue<string>();
            using (var watcher = new FileSystemWatcher(folder))
            {
                watcher.Deleted += (_, e) => seen.Enqueue("deleted " + e.Name);
                watcher.Created += (_, e) => seen.Enqueue("made " + e.Name);
                watcher.EnableRaisingEvents = true;
                Keep("/moved/KillerScan");
                Thread.Sleep(500);
            }
            Say("it follows a copy that was moved", Read() == Text(packaged, "/moved/KillerScan"));
            Say("in a way Plasma notices", seen.SequenceEqual(["deleted KillerScan.desktop", "made KillerScan.desktop"]));
            Say("and leaves nothing else in the folder", Directory.GetFiles(folder).Length == 1);
            Put(Text(packaged.Replace("Name[de]=", "Name[de]=Alt "), "/new/KillerScan"));
            Keep("/new/KillerScan");
            Say("another version's list is brought up to date", Read() == Text(packaged, "/new/KillerScan"));
            foreach (var (what, from, to) in new[] { ("its place in the menu", "NoDisplay=true", "NoDisplay=false"), ("the command", "Exec=/new/KillerScan\n", "Exec=/new/KillerScan --x11\n"), ("a command in the list", "--show history", "--show keep-alive") })
            {
                Clear();
                Keep("/new/KillerScan");
                string changed = Read().Replace(from, to);
                Put(changed);
                Keep("/other/KillerScan");
                Say($"an entry where the person changed {what} is left alone", changed.Contains(to) && Read() == changed);
            }
            Put("[Desktop Entry]\nType=Application\nName=KillerScan\nExec=/mine/KillerScan\n");
            Keep("/new/KillerScan");
            Say("so is one the person made", Read().Contains("/mine/"));

            // Another version's icon replaces the one KillerScan wrote, and never one the person chose.
            Clear();
            Keep("/new/KillerScan");
            byte[] first = icon;
            icon = [6, 7, 8];
            // Windows doesn't let an open file be swapped, so there this only checks the outcome.
            using (var open = OperatingSystem.IsWindows() ? null : File.OpenRead(picture))
            {
                Keep("/new/KillerScan");
                byte[] before = new byte[8];
                if (open != null) Say("the older icon is swapped for a finished one, never written over", before[..open.ReadAtLeast(before, 8, false)].SequenceEqual(first));
            }
            Say("another version brings its icon", Has(icon));
            Say("and leaves nothing else beside it", Directory.GetFileSystemEntries(Path.GetDirectoryName(picture)!).Length == 1);
            byte[] second = icon;
            icon = [10, 11];
            void Locked(bool locked)
            {
                if (OperatingSystem.IsWindows()) File.SetAttributes(picture, locked ? FileAttributes.ReadOnly : FileAttributes.Normal);
                else File.SetUnixFileMode(Path.GetDirectoryName(picture)!, UnixFileMode.UserRead | UnixFileMode.UserExecute | (locked ? 0 : UnixFileMode.UserWrite));
            }
            Locked(true);
            Keep("/new/KillerScan");
            bool kept = Has(second);
            Locked(false);
            Keep("/new/KillerScan");
            Say("one that couldn't be replaced is replaced at a later start", kept && Has(icon));
            File.WriteAllBytes(picture, other);
            icon = [9];
            Keep("/new/KillerScan");
            Say("but not over one the person chose", Has(other));

            // A folder of icons KillerScan can't write to, here because a file has its name.
            Clear();
            Directory.CreateDirectory(home);
            File.WriteAllText(Path.Combine(home, "icons"), "");
            Keep("/new/KillerScan");
            Say("an icon that can't be written doesn't cost the entry", File.Exists(file));

            // A full disk costs the entry or the icon only until there is room again.
            if (args.Length > 1)
            {
                home = Path.Combine(args[1], "home");
                file = Path.Combine(home, "applications", "KillerScan.desktop");
                picture = Path.Combine(home, "icons", "hicolor", "256x256", "apps", "killerscan.png");
                icon = new byte[20000];
                foreach (string lost in new[] { file, picture })
                {
                    Clear();
                    Keep("/new/KillerScan");
                    File.Delete(lost);
                    string filler = Path.Combine(args[1], "filler");
                    using (var fill = new FileStream(filler, FileMode.Create, FileAccess.Write, FileShare.None, bufferSize: 0))
                    {
                        try { while (true) fill.Write(new byte[4096]); } catch (IOException) { }
                        if (lost == picture) fill.SetLength(fill.Length - 4096);   // room for its start; the entry would fit in that
                    }
                    Keep("/new/KillerScan");
                    Say($"a full disk leaves no part of {Path.GetFileName(lost)}", !File.Exists(lost));
                    File.Delete(filler);
                    Keep("/new/KillerScan");
                    Say("and the next start with room writes it", Read() == Text(packaged, "/new/KillerScan") && Has(icon));
                }
                Clear();
                home = Path.Combine(work, "home");
                file = Path.Combine(home, "applications", "KillerScan.desktop");
                picture = Path.Combine(home, "icons", "hicolor", "256x256", "apps", "killerscan.png");
            }

            // A package's own entry takes over.
            Clear();
            icon = first;
            Keep("/new/KillerScan");
            Directory.CreateDirectory(Path.GetDirectoryName(package)!);
            File.WriteAllText(package, packaged);
            icon = [6, 7, 8];
            Keep("/opt/KillerScan/KillerScan");
            Say("the entry goes once a package has its own, with its icon", !File.Exists(file) && !File.Exists(picture));
            Put(Text(packaged, "/new/KillerScan"));
            Directory.CreateDirectory(Path.GetDirectoryName(picture)!);
            File.WriteAllBytes(picture, other);
            Keep("/opt/KillerScan/KillerScan");
            Say("an icon the person chose stays", !File.Exists(file) && Has(other));
            Keep("/opt/KillerScan/KillerScan");
            Say("and none is written beside a package's", !File.Exists(file));
        }
        finally { if (Directory.Exists(work)) Directory.Delete(work, true); }
        Console.WriteLine(_failed == 0 ? "PASS" : $"FAIL: {_failed}");
        return _failed == 0 ? 0 : 1;
    }

    private static Dictionary<string, Dictionary<string, string>> Groups(string text)
    {
        var groups = new Dictionary<string, Dictionary<string, string>>();
        Dictionary<string, string>? group = null;
        foreach (string line in text.Split('\n').Where(l => l.Length > 0))
            if (line[0] == '[') groups.Add(line[1..^1], group = []);
            else group!.Add(line[..line.IndexOf('=')], line[(line.IndexOf('=') + 1)..]);   // Add throws on a key written twice
        return groups;
    }

    // The language a desktop asks for. KillerScan has one Portuguese and one Norwegian, and two kinds of Chinese.
    private static string NameKey(string file) => Path.GetFileNameWithoutExtension(file) switch
    {
        "en-US" => "Name",
        "zh-CN" => "Name[zh_CN]",
        "zh-TW" => "Name[zh_TW]",
        var tag => $"Name[{tag.Split('-')[0]}]",
    };

    private static string Words(string file, string key) =>
        XDocument.Load(file).Root!.Elements().Single(e => e.Attributes().Any(a => a.Name.LocalName == "Key" && a.Value == key)).Value;

    private static void Say(string what, bool ok)
    {
        Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {what}");
        if (!ok) _failed++;
    }
}
