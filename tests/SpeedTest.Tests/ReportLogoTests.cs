using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using KillerScan.Engine;
using KillerScan.Services;

internal static class ReportLogoTests
{
    public static Task Run()
    {
        string html = ReportExport.BuildHtml([new NetworkDevice { IpAddress = "192.0.2.10" }], "192.0.2.0/24", "dark");
        // The logo travels inside the report, so opening one contacts nothing (U006).
        if (html.Contains("killerscan.net/brand") || html.Contains("<img"))
            throw new InvalidOperationException("The report must not load its logo from the network.");
        if (!html.Contains("<span id='logo' class='logo' style='display:none'><svg")
            || !html.Contains("id=\"stroke\" style=\"fill:var(--lg0)\"") || !html.Contains("flood-opacity:var(--lg1)"))
            throw new InvalidOperationException("The report carries the name on its border, with the stroke's color and the shadow's strength open.");

        string[] lines = html.Split('\n').Select(line => line.TrimEnd('\r')).ToArray();
        string Line(string prefix) => lines.Single(line => line.StartsWith(prefix, StringComparison.Ordinal));

        // Runs the report's own logo script under Windows Script Host against a minimal page.
        string script = string.Join("\r\n",
            "var wm={style:{display:''}};",
            "var logo={style:{display:'none',props:{},setProperty:function(n,v){this.props[n]=v}}};",
            "var document={documentElement:{className:''},getElementById:function(id){return id=='logo'?logo:wm}};",
            Line("var LOGOS="),
            Line("var CUSTOM_ACCENT="),
            Line("var ACC_NAMES="),
            Line("function updateLogo(){"),
            "function show(t){document.documentElement.className='theme-'+t;updateLogo();",
            "  return (logo.style.display!=='none')+','+(wm.style.display!=='none')+','+logo.style.props['--lg0']+','+logo.style.props['--lg1'];}",
            "WScript.Echo(show('bruised-red')+'|'+show('se98')+'|'+show('light')+'|'+show('black'));");
        string path = Path.Combine(Path.GetTempPath(), "KillerScan-ReportLogo-" + Guid.NewGuid().ToString("N") + ".js");
        File.WriteAllText(path, script);
        try
        {
            using var process = Process.Start(new ProcessStartInfo(
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "cscript.exe"),
                "//nologo //E:jscript \"" + path + "\"")
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true })!;
            string output = process.StandardOutput.ReadToEnd().Trim();
            string error = process.StandardError.ReadToEnd().Trim();
            process.WaitForExit();
            if (process.ExitCode != 0) throw new InvalidOperationException("Report logo script failed: " + error);
            // Bruised in red has its own stroke, Light and Black the default green accent's, and Light the softer shadow.
            // 98SE has the name in plain letters.
            const string expected = "true,false,#f8c99e,0.75|false,true,#f8c99e,0.75|true,false,#6be45c,0.42|true,false,#00ff66,0.75";
            if (output != expected)
                throw new InvalidOperationException("The report logo follows the theme. Expected " + expected + ", got " + output);
        }
        finally { File.Delete(path); }

        // A report saved under any app theme opens styled in that theme, and the switcher offers it.
        foreach (Theme theme in Enum.GetValues(typeof(Theme)))
        {
            string key = theme.ToString().ToLowerInvariant();
            string themed = ReportExport.BuildHtml([new NetworkDevice { IpAddress = "192.0.2.10" }], "192.0.2.0/24", key);
            if (!themed.Contains("html.theme-" + key + (theme is Theme.Bruised or Theme.Delirium ? "-red" : theme == Theme.Mourning ? "-purple" : theme == Theme.Sepulchre ? "-teal" : "") + "{--bg:") || !themed.Contains("['" + key + "','"))
                throw new InvalidOperationException("The report has a palette and a swatch for the " + theme + " theme.");
        }
        // Trash Polka carries the app's window ink: the ink and the accent mask as embedded PNGs, scoped to the theme and
        // left out of print and high contrast, and no other theme gets it.
        var wallpaper = ReportWallpaper.Get() ?? throw new InvalidOperationException("The Trash Polka report ink builds.");
        if (!html.Contains("html.theme-trashpolka{--tpink:url(" + wallpaper.InkUri + ")")
            || !html.Contains("html.theme-trashpolka body::before,html.theme-trashpolka .tablewrap::before{background:var(--tpink)")
            || html.IndexOf(wallpaper.InkUri, StringComparison.Ordinal) != html.LastIndexOf(wallpaper.InkUri, StringComparison.Ordinal)
            || !html.Contains("--tpmask:url(" + wallpaper.CoverageUri + ")")
            || html.IndexOf(wallpaper.CoverageUri, StringComparison.Ordinal) != html.LastIndexOf(wallpaper.CoverageUri, StringComparison.Ordinal)
            || !html.Contains("@media print,(forced-colors:active){html.theme-trashpolka body::before"))
            throw new InvalidOperationException("Every report carries the Trash Polka ink under that theme only.");
        if (System.Text.RegularExpressions.Regex.IsMatch(html, @"html\.theme-(?!trashpolka|exposure)\w+ body::(before|after)"))
            throw new InvalidOperationException("Only Trash Polka and Exposure draw a picture behind the report.");
        // Exposure carries its film once, under its own theme, left out of print and high contrast, with the name on its stroke.
        string film = ReportWallpaper.GetFilm() ?? throw new InvalidOperationException("Exposure's film for the report builds.");
        if (!film.StartsWith("data:image/jpeg;base64,", StringComparison.Ordinal) || !html.Contains("html.theme-exposure{--film:url(" + film + ")")
            || html.IndexOf(film, StringComparison.Ordinal) != html.LastIndexOf(film, StringComparison.Ordinal)
            || !html.Contains("@media print,(forced-colors:active){html.theme-exposure body::before") || !html.Contains("'exposure':['#8a2d0b','0.75']")
            || !System.Text.RegularExpressions.Regex.IsMatch(html, "<path id=\"name\" style=\"fill:var\\(--lg2,#080808\\)[^>]* d=\"M\\d") || !html.Contains("html.theme-exposure .logo{--lg2:#f6ead6"))
            throw new InvalidOperationException("Every report carries Exposure's film and its name under that theme only.");
        // As in the app: what lies on the film is nearly black without film of its own, and headings are dark on paper.
        string exposure = Line("html.theme-exposure{--bg:");
        if (!exposure.Contains("--pane:#080504;") || !exposure.Contains("--surface:#c2b397;") || html.Contains("theme-exposure .tablewrap::before")
            || !html.Contains("html.theme-exposure th,html.theme-exposure th:hover{color:#150d0a}"))
            throw new InvalidOperationException("Exposure's report has a nearly black table with dark headings on beige.");
        using (var jpeg = new MemoryStream(Convert.FromBase64String(film.Substring(film.IndexOf(',') + 1))))
        {
            var frame = System.Windows.Media.Imaging.BitmapDecoder.Create(jpeg, System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad).Frames[0];
            if (frame.PixelWidth != ReportWallpaper.Width || frame.PixelHeight != ReportWallpaper.Height) throw new InvalidOperationException($"The film is {frame.PixelWidth}x{frame.PixelHeight}.");
        }
        static byte[] Decode(string uri) => Convert.FromBase64String(uri.Substring(uri.IndexOf(',') + 1));
        using (var inkPng = new MemoryStream(Decode(wallpaper.InkUri)))
        using (var maskPng = new MemoryStream(Decode(wallpaper.CoverageUri)))
        {
            var ink = System.Windows.Media.Imaging.BitmapDecoder.Create(inkPng, System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad).Frames[0];
            var mask = System.Windows.Media.Imaging.BitmapDecoder.Create(maskPng, System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad).Frames[0];
            if (ink.PixelWidth != ReportWallpaper.Width || mask.PixelHeight != ReportWallpaper.Height)
                throw new InvalidOperationException("The report ink is " + ReportWallpaper.Width + "x" + ReportWallpaper.Height + ".");
            int Covered(System.Windows.Media.Imaging.BitmapSource frame)
            {
                var px = new byte[frame.PixelWidth * frame.PixelHeight * 4];
                new System.Windows.Media.Imaging.FormatConvertedBitmap(frame, System.Windows.Media.PixelFormats.Bgra32, null, 0).CopyPixels(px, frame.PixelWidth * 4, 0);
                int n = 0;
                for (int i = 3; i < px.Length; i += 4) if (px[i] > 0) n++;
                return n;
            }
            int inkPixels = Covered(ink), accentPixels = Covered(mask), total = ink.PixelWidth * ink.PixelHeight;
            if (inkPixels < total / 50 || accentPixels < total / 50)
                throw new InvalidOperationException($"The report ink carries both layers: {inkPixels} ink and {accentPixels} accent pixels of {total}.");
        }
        Console.WriteLine($"report html {html.Length / 1024} KB, ink {wallpaper.InkUri.Length / 1024} KB, accent {wallpaper.CoverageUri.Length / 1024} KB, film {film.Length / 1024} KB");
        // Reports go out by email, and the two pictures are most of one.
        if (html.Length > 900 * 1024) throw new InvalidOperationException($"A one-device report takes {html.Length / 1024} KB, and 900 is enough.");

        // A theme the report does not know opens in Dark rather than unstyled.
        string unknown = ReportExport.BuildHtml([], "192.0.2.0/24", "nosuchtheme");
        if (!unknown.Contains("class='theme-dark'") || !unknown.Contains("setTheme(saved||'dark')"))
            throw new InvalidOperationException("A report in an unknown theme falls back to Dark.");

        // The accent and the name of Delirium's teal are peach, as in the app.
        foreach (var (key, accent) in new[] { ("delirium-teal", "#ffb199") })
            if (!Line("html.theme-" + key + "{").Contains("--accent:" + accent + ";") || ReportLogoColors.Variants[key][0] != accent)
                throw new InvalidOperationException("The report's accent and logo in " + key + " are " + accent + ".");
        return Task.CompletedTask;
    }
}
