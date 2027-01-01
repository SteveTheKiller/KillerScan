using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using KillerScan.Models;

namespace KillerScan.Services
{
    /// <summary>
    /// Turns a list of discovered devices into a CSV file or a styled, interactive HTML report.
    ///
    /// Localized WITH A FALLBACK (see L below), because this runs in two very different places:
    /// from the app, where a resource dictionary is loaded and the report should read in the same
    /// language as the window that produced it, and from the command line, where there is no
    /// Application at all and English is the right answer anyway.
    ///
    /// Pure: no window, no dialogs, no file IO - it returns the document as a string and the caller
    /// decides where it lands. That is what lets the same two writers serve the export menu and the
    /// headless command line without either one growing its own copy.
    ///
    /// Column headers stay English (machine-readable) per project convention.
    /// </summary>
    internal static class ReportExport
    {
        /// <summary>The report's logo, carried inside the report so opening one contacts nothing.
        /// One copy of the website's artwork with the stroke's color and the shadow's strength as CSS
        /// variables (--lg0 and --lg1); ReportLogoColors holds them for each theme and accent. Both come from
        /// tools\Build-ReportLogo.ps1. Empty if the resource is missing, which leaves the text
        /// wordmark.</summary>
        private static readonly Lazy<string> LogoSvg = new(() =>
        {
            using var stream = typeof(ReportExport).Assembly.GetManifestResourceStream("KillerScan.ReportLogo.svg");
            if (stream == null) return string.Empty;
            using var reader = new System.IO.StreamReader(stream);
            // "Scan" becomes a path of its own, so a theme can have it in a light color (--lg2) with an edge in the stroke's.
            return ShortLines(System.Text.RegularExpressions.Regex.Replace(reader.ReadToEnd().Trim(), "<path fill=\"#080808\" d=\"([^\"]*)\"/>", letters =>
            {
                var killer = new StringBuilder();
                var scan = new StringBuilder();
                foreach (System.Text.RegularExpressions.Match shape in System.Text.RegularExpressions.Regex.Matches(letters.Groups[1].Value, @"M\s*([\d.]+)[^M]*"))
                    (double.Parse(shape.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) < ScanBegins ? killer : scan).Append(shape.Value);
                return "<path fill=\"#080808\" d=\"" + killer + "\"/>\n<path id=\"name\" style=\"fill:var(--lg2,#080808);stroke:var(--lg0);stroke-width:var(--lg3,0);paint-order:stroke\" d=\"" + scan + "\"/>";
            }));
        });

        // The same outlines with each point as the step from the one before it, which takes much less room than its full place.
        private static string ShortLines(string svg) =>
            System.Text.RegularExpressions.Regex.Replace(svg, @"M(\d+) (\d+)((?:L\d+ \d+)+)", shape =>
            {
                int x = int.Parse(shape.Groups[1].Value), y = int.Parse(shape.Groups[2].Value);
                var steps = new StringBuilder($"M{x} {y}l");
                foreach (string point in shape.Groups[3].Value.Substring(1).Split('L'))
                {
                    string[] at = point.Split(' ');
                    int dx = int.Parse(at[0]) - x, dy = int.Parse(at[1]) - y;
                    if (dx >= 0 && steps[steps.Length - 1] != 'l') steps.Append(' ');
                    steps.Append(dx).Append(dy < 0 ? "" : " ").Append(dy);
                    (x, y) = (x + dx, y + dy);
                }
                return steps.ToString();
            });

        // Between the last letter of "Killer" and the first of "Scan" in Resources/report-logo.svg.
        private const double ScanBegins = 4810;

        // Exposure has no artwork of its own among the website's: its stroke is the theme's dark rust with the
        // app's name in white on it (HeadingMarkerBrush, WordmarkNameBrush), and its shadow a dark theme's.
        // A shadow of 0.75 is the usual one, which the report's script puts in where none is named.
        private static string LogoTable() => "{" + string.Join(",", ReportLogoColors.Variants.Select(v =>
            "'" + v.Key + "':[" + string.Join(",", v.Value.Where(c => c != "0.75").Select(c => "'" + c + "'")) + "]").Append("'exposure':['#8a2d0b','0.75']")) + "}";

        /// <summary>Exposure's background in rust, which its film lies on, and the dark fill that colors the film (Themes/Exposure.xaml).</summary>
        internal const string FilmBackground = "#150d0a", FilmFill = "#662108";

        // The light on the film (Controls/FilmInk.cs) as CSS: a sharp leak down the right edge that is white at the edge itself, a
        // glow in the lower left corner, a weak one over it along the left edge, and the page darker toward its corners.
        private static string FilmLight()
        {
            static string Number(double value) => value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
            string corners = string.Join(",", KillerScan.Controls.FilmInk.Vignette.Where((_, i) => i % 3 == 0)
                .Select(s => "rgba(0,0,0," + Number(s.Alpha) + ") " + Number(s.At * 100) + "%"));
            const string heat = "#fff 0,#fffae4 5%,rgba(255,222,130,.92) 13%,rgba(255,140,30,.74) 25%,rgba(196,54,6,.48) 44%,rgba(70,10,2,.26) 70%,transparent";
            return "linear-gradient(to left,#fff 0,#fffae4 1px,rgba(255,222,130,.85) 2.5px,rgba(255,140,30,.6) 5px,rgba(196,54,6,.34) 8px,transparent 13px),"
                + "radial-gradient(ellipse min(34px,3vw) 30% at 100% 31%," + heat + "),"
                + "radial-gradient(ellipse min(27px,2.4vw) 26% at 100% 62%," + heat + "),"
                + "radial-gradient(ellipse min(90px,8vw) 52% at 100% 46%,rgba(196,54,6,.26),rgba(92,18,4,.16) 50%,transparent),"
                + "radial-gradient(ellipse min(480px,44vw) 380px at 0 97%,rgba(206,62,8,.3),rgba(92,18,4,.24) 40%,rgba(46,9,2,.12) 70%,transparent),"
                + "radial-gradient(ellipse min(260px,30vw) 34% at 0 58%,rgba(92,18,4,.3),transparent),"
                + "radial-gradient(ellipse " + Number(KillerScan.Controls.FilmInk.ReachX * 100) + "% " + Number(KillerScan.Controls.FilmInk.ReachY * 100) + "% at "
                + Number(KillerScan.Controls.FilmInk.CenterX * 100) + "% " + Number(KillerScan.Controls.FilmInk.CenterY * 100) + "%," + corners + ")";
        }

        /// <summary>Comma-separated devices, IP-ordered, every field quoted.</summary>
        /// <summary>Resource lookup that survives having no Application - the CLI builds reports
        /// with no WPF resources loaded, and gets the English fallback. Also used for the JS string
        /// literals below, so those are escaped for a single-quoted JavaScript string.</summary>
        private static string TrashPolkaInkOpacity()
            => KillerScan.Controls.TrashPolkaInk.BackgroundOpacity.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

        private static string L(string key, string fallback) =>
            System.Windows.Application.Current?.TryFindResource(key) as string ?? fallback;

        /// <summary>L, escaped to sit inside a single-quoted JavaScript string literal.</summary>
        private static string Ljs(string key, string fallback)
        {
            // A translation can come from a --lang-file, so every character that could end the
            // string or the script element (quotes, backslash, < > &, line breaks, U+2028/9 and
            // other controls) is written as a \u escape.
            string text = L(key, fallback);
            var sb = new StringBuilder(text.Length);
            foreach (char c in text)
            {
                if (c < 0x20 || c is '\\' or '\'' or '"' or '<' or '>' or '&' or '\u007f' || c == (char)0x2028 || c == (char)0x2029)
                    sb.Append("\\u").Append(((int)c).ToString("x4", System.Globalization.CultureInfo.InvariantCulture));
                else sb.Append(c);
            }
            return sb.ToString();
        }

        internal static string SpreadsheetSafeValue(string? value)
        {
            string text = value ?? string.Empty;
            int first = 0;
            while (first < text.Length && (char.IsWhiteSpace(text[first]) || char.IsControl(text[first])))
                first++;
            if (first >= text.Length || "=+-@".IndexOf(text[first]) < 0) return text;
            // A sign with nothing after it, such as the "-" shown for a host with no open ports,
            // is plain text to a spreadsheet and stays as written.
            bool loneSign = (text[first] == '-' || text[first] == '+')
                && text.Substring(first + 1).Trim().Length == 0;
            return loneSign ? text : "'" + text;
        }

        // Device text comes from the network. A copy drops C0, DEL and C1 controls so a pasted
        // hostname cannot carry a newline or an escape sequence into a shell.
        internal static string ClipboardText(string? value)
        {
            string text = value ?? string.Empty;
            var sb = new StringBuilder(text.Length);
            foreach (char c in text)
                if (c >= 0x20 && !(c >= 0x7f && c <= 0x9f)) sb.Append(c);
            return sb.ToString();
        }

        // A tab-joined copy pastes into spreadsheet cells, so each field is also kept formula-inert.
        internal static string ClipboardDetails(params string?[] fields) =>
            string.Join("\t", fields.Select(field => SpreadsheetSafeValue(ClipboardText(field))));

        internal static string CsvField(string? value) =>
            "\"" + SpreadsheetSafeValue(value).Replace("\"", "\"\"") + "\"";

        internal const string CsvHeader = "IP Address,Hostname,MAC Address,Vendor,Type,Open Ports,Confidence,Evidence,Access";

        internal static string?[] CsvValues(NetworkDevice device) =>
            [device.IpAddress, device.Hostname, device.MacAddress, device.Vendor, device.DeviceType, device.OpenPortsDisplay,
                device.Recognition?.Confidence.ToString(), RecognitionText.Csv(device.Recognition), AccessWording.Csv(device)];

        internal static string BuildCsv(IEnumerable<NetworkDevice> devices)
        {
            var sb = new StringBuilder();
            // Confidence, Evidence and Access come last, so scripts that read the first six
            // columns by position keep working.
            sb.AppendLine(CsvHeader);
            foreach (var d in devices.OrderBy(d => d.IpSortKey))
                sb.AppendLine(string.Join(",", CsvValues(d).Select(CsvField)));
            return sb.ToString();
        }

        /// <summary>The themes whose color changes the whole page, the color each opens in, and its dots. Each color has a
        /// palette of its own in <see cref="ReportThemes"/> and is named with it: bruised-red, sepulchre-teal and so on.</summary>
        private static readonly (string Theme, string Opens, string Dots)[] OwnColors =
        [
            ("bruised", "red", "red:'#cc1a2b',orange:'#e3701d',yellow:'#edd22e',green:'#138a42',teal:'#1a8888',blue:'#1a7db0',purple:'#991fe8',magenta:'#c63288'"),
            ("mourning", "purple", "red:'#d197a1',orange:'#dba682',yellow:'#dbcd88',green:'#9cb999',teal:'#99cec2',blue:'#9ec5e1',purple:'#aea3c3',magenta:'#c89ec3'"),
            // Delirium's windows go from one color to another, and a dot shows both, from top to bottom.
            ("delirium", "red", "red:'linear-gradient(#641d25,#2f2853)',orange:'linear-gradient(#6e3a0c,#182c52)',yellow:'linear-gradient(#73510a,#47234f)',green:'linear-gradient(#0e4b31,#522d16)',"
                + "teal:'linear-gradient(#563343,#365b58)',blue:'linear-gradient(#17326f,#561430)',purple:'linear-gradient(#5e1764,#004a4c)',magenta:'linear-gradient(#6e144c,#40430f)'"),
            ("sepulchre", "teal", "red:'#8f5654',orange:'#9d5113',yellow:'#edd14d',green:'#507153',teal:'#487074',blue:'#4e6a8f',purple:'#6e5f8c',magenta:'#865772'"),
        ];

        /// <summary>The app's theme as a report names it, with its color where that changes the whole page.</summary>
        internal static string ThemeOnScreen
        {
            get
            {
                string theme = ThemeManager.Current.ToString().ToLowerInvariant();
                return OwnColors.Any(own => own.Theme == theme) ? theme + "-" + ThemeManager.AccentChoiceFor(ThemeManager.Current).ToString().ToLowerInvariant() : theme;
            }
        }

        /// <summary>The palette a theme's name stands for, or null for a name the report doesn't know. Blood, Greed, Cyanotic,
        /// Malaise and Ectoplasm were themes of their own before 2.1.0, and /theme still takes them.</summary>
        internal static string? PaletteOf(string? themeKey)
        {
            string key = (themeKey ?? "").ToLowerInvariant() switch
            {
                "blood" => "bruised-red", "greed" => "bruised-green", "cyanotic" => "bruised-blue",
                "malaise" => "delirium-teal", "ectoplasm" => "delirium-purple", var name => name,
            };
            foreach (var own in OwnColors) if (key == own.Theme) key += "-" + own.Opens;
            return ReportThemes.Any(t => t.Key == key) ? key : null;
        }

        /// <summary>
        /// Self-contained HTML report: the device table plus a theme and accent switcher and
        /// click-to-sort columns. <paramref name="themeKey"/> is the theme the report opens in,
        /// lower-case ("dark", "black", ...); every app palette is embedded either way.
        /// </summary>
        internal static string BuildHtml(IEnumerable<NetworkDevice> devices, string subnetText, string themeKey)
            => BuildSnapshotHtml(devices, subnetText, themeKey, DateTimeOffset.Now, ScanCompletion.Complete);

        internal static string BuildSnapshotHtml(IEnumerable<NetworkDevice> devices, string subnetText, string themeKey,
            DateTimeOffset scannedAt, ScanCompletion completion, KillerScan.Models.ScanRefresh? refresh = null,
            string location = "", string adapter = "")
        {
            // A theme without a report palette would open unstyled, so it opens in Dark.
            string current = PaletteOf(themeKey) ?? "dark";
            var list = devices.OrderBy(d => d.IpSortKey).ToList();
            var sb = new StringBuilder();

            sb.AppendLine("<!DOCTYPE html>");
            // The report is written in the app's language, so it says so for screen readers,
            // spell checkers and translation tools.
            // Arabic, Hebrew, Persian and Urdu reports read right to left, like the window that wrote them.
            string dir = LayoutDirection.Current == System.Windows.FlowDirection.RightToLeft ? "rtl" : "ltr";
            sb.AppendLine($"<html lang='{Esc(LocaleManager.LanguageTag)}' dir='{dir}' class='theme-{current}'><head><meta charset='utf-8'/>");
            sb.AppendLine("<meta name='viewport' content='width=device-width, initial-scale=1'/>");
            sb.AppendLine($"<title>{Esc(L("Str_Rep_Title", "KillerScan Report"))}</title>");
            sb.AppendLine("<style>");

            // Per-theme variable blocks (built without string interpolation to avoid brace escaping).
            // The device types' colors stand once for all, and a theme has only the ones that differ.
            var usual = TypeMapFor("dark");
            string[] plain = [.. TypeSlugs.Select(slug => $"--t-{slug}:{usual[slug]};")];
            sb.AppendLine("html{" + string.Concat(plain) + "}");
            string[] Values(ReportTheme t)
            {
                var ty = TypeMapFor(t.Key);
                return
                [
                    $"--bg:{t.Bg};", $"--surface:{t.Surface};", $"--pane:{t.Pane};", $"--accent:{t.Accent};", $"--text:{t.Text};",
                    $"--muted:{t.Muted};", $"--border:{t.Border};", $"--hover:{t.Hover};",
                    .. TypeSlugs.Select(slug => $"--t-{slug}:{ty[slug]};")
                ];
            }
            // What most colors of a theme have in common stands once for them too, and the others say what they have instead.
            foreach (var family in ReportThemes.GroupBy(t => OwnColors.FirstOrDefault(own => t.Key.StartsWith(own.Theme + "-", StringComparison.Ordinal)).Theme ?? t.Key))
            {
                string[] common = [.. family.SelectMany(Values).GroupBy(value => value).Where(same => same.Count() > family.Count() / 2 && family.Count() > 1).Select(same => same.Key).Except(plain)];
                // A usual color is only said where the theme's common one would stand in its place.
                bool Said(string value) => !plain.Contains(value) || common.Any(other => other.StartsWith(value.Substring(0, value.IndexOf(':') + 1), StringComparison.Ordinal));
                if (common.Length > 0) sb.AppendLine($"html[class*=theme-{family.Key}]{{{string.Concat(common)}}}");
                foreach (var t in family) sb.AppendLine($"html.theme-{t.Key}{{{string.Concat(Values(t).Except(common).Where(Said))}}}");
            }

            sb.AppendLine("*{box-sizing:border-box}");
            sb.AppendLine("body{margin:0;background:var(--bg);color:var(--text);font-family:-apple-system,'Segoe UI',Roboto,sans-serif;padding:24px;line-height:1.5}");
            sb.AppendLine(".wrap{max-width:1100px;margin:0 auto}");
            sb.AppendLine(".topbar{display:flex;justify-content:space-between;align-items:center;gap:16px;flex-wrap:wrap;margin-bottom:8px}");
            sb.AppendLine(".brand{display:flex;align-items:center;gap:10px;min-height:38px}");
            sb.AppendLine(".logo svg{height:48px;width:auto;display:block;margin:-6px 0}");
            sb.AppendLine(".wordmark{font-family:Consolas,'Courier New',monospace;font-size:27px;font-weight:700;letter-spacing:.5px}");
            sb.AppendLine(".wordmark .k{color:var(--text)}.wordmark .s{color:var(--accent)}");
            sb.AppendLine(".switchers{display:flex;flex-direction:column;gap:6px;align-items:flex-end}");
            sb.AppendLine(".swrow{display:flex;align-items:center;gap:8px}");
            sb.AppendLine(".swlabel{color:var(--muted);font-size:10px;font-family:Consolas,monospace;letter-spacing:.5px;text-transform:uppercase}");
            sb.AppendLine(".themesw{display:flex;flex-wrap:wrap;gap:7px;align-items:center}");
            sb.AppendLine(".themesw button{width:18px;height:18px;border-radius:50%;border:2px solid var(--border);cursor:pointer;padding:0;outline:none;transition:transform .1s}");
            sb.AppendLine(".themesw button:hover{transform:scale(1.15)}.themesw button.active{border-color:var(--text)}");
            sb.AppendLine(".meta{color:var(--muted);font-size:13px;margin:0 0 18px}.meta b{color:var(--text)}");
            sb.AppendLine(".tablewrap{overflow-x:auto;border:1px solid var(--border);background-color:var(--pane);background-image:radial-gradient(rgba(255,255,255,.035) .65px,transparent .75px);background-size:3px 3px}");
            // The shadow sits on a frame around the table, so a theme can clip the table itself without losing it.
            sb.AppendLine(".tableframe{box-shadow:0 10px 30px rgba(0,0,0,.45)}html.theme-se98 .tableframe{box-shadow:none}");
            sb.AppendLine("html.theme-se98 .tablewrap{border-color:#000;background-image:linear-gradient(45deg,#f2f2f2 25%,transparent 25%,transparent 75%,#f2f2f2 75%),linear-gradient(45deg,#f2f2f2 25%,#fff 25%,#fff 75%,#f2f2f2 75%);background-position:0 0,1px 1px;background-size:2px 2px}");
            sb.AppendLine("table{border-collapse:collapse;width:100%;min-width:760px}");
            sb.AppendLine("th{background:var(--surface);color:var(--muted);text-align:left;padding:10px 14px;font-size:12px;font-weight:600;font-family:Consolas,monospace;letter-spacing:.3px;position:sticky;top:0;white-space:nowrap;cursor:pointer;user-select:none}");
            sb.AppendLine("th:hover{color:var(--text)}th .arrow{display:inline-block;width:10px;font-size:10px;opacity:.7}");
            sb.AppendLine(".sortbtn{background:none;border:0;margin:0;padding:0;font:inherit;color:inherit;letter-spacing:inherit;text-align:left;white-space:nowrap;cursor:pointer}");
            sb.AppendLine(".sortbtn:focus-visible{outline:2px solid var(--accent);outline-offset:3px}");
            sb.AppendLine("td{border-top:1px solid var(--border);padding:9px 14px;font-size:13px;white-space:nowrap}");
            sb.AppendLine("td.vendor{white-space:normal}tbody tr:hover td{background:var(--hover)}");
            // Addresses and port lists keep their left-to-right order inside a right-to-left table.
            sb.AppendLine(".mono{font-family:Consolas,monospace;direction:ltr;unicode-bidi:isolate}");
            sb.AppendLine("[dir=rtl] th,[dir=rtl] .sortbtn,[dir=rtl] .mono{text-align:right}");
            sb.AppendLine(".type{font-weight:600;color:var(--row,var(--text))}");   // a type without a color of its own, such as Network
            foreach (var slug in TypeSlugs)
                sb.AppendLine($".type.t-{slug}{{color:var(--t-{slug})}}");
            sb.AppendLine("tbody tr:hover .type{color:var(--row,var(--text))}");   // as in the app, where the row under the mouse has words of one color
            sb.AppendLine(".footer{color:var(--muted);font-size:11px;margin-top:18px;opacity:.85}");
            sb.AppendLine(".footer a{color:var(--accent);text-decoration:none}.footer a:hover{text-decoration:underline}");
            sb.AppendLine("@media(max-width:640px){body{padding:12px}.wordmark{font-size:22px}th,td{padding:8px 10px;font-size:12px}}");
            // Trash Polka's window ink behind the page, the same piece and opacity as the app's window background. The
            // accent marks are a mask filled with --accent, laid over the rest of the ink. Every report carries it, so
            // switching a report to Trash Polka shows it too; printing and Windows high contrast leave it out.
            if (ReportWallpaper.Get() is { } wallpaper)
            {
                string opacity = TrashPolkaInkOpacity();
                sb.Append("html.theme-trashpolka body::before,html.theme-trashpolka body::after{content:'';position:fixed;inset:0;z-index:-1;pointer-events:none;opacity:")
                  .Append(opacity).AppendLine("}");
                // Each picture is embedded once, as a variable on the root, and both the page and the table use it.
                sb.Append("html.theme-trashpolka{--tpink:url(").Append(wallpaper.InkUri).Append(");--tpmask:url(").Append(wallpaper.CoverageUri).AppendLine(")}");
                sb.AppendLine("html.theme-trashpolka body::before,html.theme-trashpolka .tablewrap::before{background:var(--tpink) center/cover no-repeat}");
                sb.AppendLine("html.theme-trashpolka body::after,html.theme-trashpolka .tablewrap::after{background:var(--accent);-webkit-mask:var(--tpmask) center/cover no-repeat;mask:var(--tpmask) center/cover no-repeat}");
                // The device table is a screen, as in the app: the same ink runs through it at screen strength. The layers
                // are fixed to the viewport like the page's, so they line up with the ink around the table, and the
                // table's clip keeps them inside it. The header stays a solid band over them.
                string screen = KillerScan.Controls.TrashPolkaInk.ScreenOpacity.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
                sb.AppendLine("html.theme-trashpolka .tablewrap{position:relative;isolation:isolate;clip-path:inset(0)}");
                sb.Append("html.theme-trashpolka .tablewrap::before,html.theme-trashpolka .tablewrap::after{content:'';position:fixed;inset:0;z-index:-1;pointer-events:none;opacity:")
                  .Append(screen).AppendLine("}");
                // The app's table colors: an accent line under the grained header, #555555 row lines (PaneBorderBrush) and
                // every other row lifted by RowAltBrush (#18FFFFFF).
                sb.AppendLine("html.theme-trashpolka th{border-bottom:1px solid var(--accent);background-image:radial-gradient(rgba(255,255,255,.035) .65px,transparent .75px);background-size:3px 3px}");
                sb.AppendLine("html.theme-trashpolka td{border-top-color:#555555}html.theme-trashpolka tbody tr:first-child td{border-top:0}");
                sb.AppendLine("html.theme-trashpolka tbody tr:nth-child(even) td{background:rgba(255,255,255,.094)}html.theme-trashpolka tbody tr:hover td{background:var(--hover)}");
                sb.AppendLine("@media print,(forced-colors:active){html.theme-trashpolka body::before,html.theme-trashpolka body::after,html.theme-trashpolka .tablewrap::before,html.theme-trashpolka .tablewrap::after{display:none}}");
            }
            sb.AppendLine("html.theme-exposure .logo{--lg2:#f6ead6;--lg3:150}");
            // Mourning's page is light with dark words and its table dark with white ones. Lavender's page is dark and its headings light.
            sb.AppendLine("html[class*=theme-mourning] td{color:#fff;--accent:#fff;--row:#fff}html.theme-mourning-purple th,html.theme-mourning-purple th:hover{color:#211c2b}");
            // Exposure's film behind the page with the app's light on it, and fainter in the table, as on the app's screens.
            if (ReportWallpaper.GetFilm() is { } film)
            {
                sb.AppendLine("html.theme-exposure body::before,html.theme-exposure .tablewrap::before{content:'';position:fixed;inset:0;z-index:-1;pointer-events:none}");
                sb.Append("html.theme-exposure{--film:url(").Append(film).AppendLine(")}");
                sb.Append("html.theme-exposure body::before{background:").Append(FilmLight()).AppendLine(",var(--film) top center/cover no-repeat}");
                sb.AppendLine("html.theme-exposure .tablewrap{position:relative;isolation:isolate;clip-path:inset(0)}");
                sb.Append("html.theme-exposure .tablewrap::before{background:var(--film) top center/cover no-repeat;opacity:")
                  .Append(KillerScan.Controls.FilmInk.ScreenOpacity.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)).AppendLine("}");
                // The app's table: every other row lifted by RowAltBrush.
                sb.AppendLine("html.theme-exposure tbody tr:nth-child(even) td{background:rgba(246,234,216,.078)}html.theme-exposure tbody tr:hover td{background:var(--hover)}");
                sb.AppendLine("@media print,(forced-colors:active){html.theme-exposure body::before,html.theme-exposure .tablewrap::before{display:none}}");
            }
            sb.AppendLine("</style></head><body><div class='wrap'>");

            // Header: the embedded logo in the theme's colors, or the Consolas wordmark (Killer in text color,
            // Scan in accent) for a theme without one, such as 98SE.
            sb.AppendLine("<div class='topbar'><div class='brand'>");
            sb.AppendLine("<span id='logo' class='logo' style='display:none'>" + LogoSvg.Value + "</span>");
            sb.AppendLine("<span id='wm' class='wordmark'><span class='k'>Killer</span><span class='s'>Scan</span></span>");
            sb.AppendLine("</div><div class='switchers'>");
            sb.AppendLine($"<div class='swrow'><span class='swlabel'>{Esc(L("Str_Rep_Theme", "Theme"))}</span><div class='themesw' id='themesw'></div></div>");
            sb.AppendLine($"<div class='swrow' id='accentrow'><span class='swlabel'>{Esc(L("Str_Rep_Accent", "Accent"))}</span><div class='themesw' id='accentsw'></div></div>");
            sb.AppendLine("</div></div>");

            // Three separate words rather than one sentence with the values substituted in: the
            // bold values sit between them, so a language that reorders the clause still gets to.
            string state = completion switch
            {
                ScanCompletion.Canceled => L("Str_St_ScanCanceled", "Scan canceled"),
                ScanCompletion.Partial => L("Str_History_Partial", "Partial scan"),
                _ => string.Empty
            };
            string status = state.Length == 0 ? string.Empty : " &middot; <b>" + Esc(state) + "</b>";
            // Where the scan was run from, so a ticket shows which site and which network card.
            if (location.Length > 0) status += $" &middot; {Esc(L("Str_Rep_Location", "Location"))} <b>{Esc(location)}</b>";
            if (adapter.Length > 0) status += $" &middot; {Esc(L("Str_Rep_Adapter", "Adapter"))} <b>{Esc(adapter)}</b>";
            // Manual rescans changed some rows after the scan time above, so say when and how many.
            if (refresh != null)
            {
                status += $" &middot; {Esc(L("Str_Rep_Refreshed", "Refreshed later"))} <b>{refresh.At.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture)}</b>" +
                    $" &middot; <b>{refresh.Refreshed}</b> {Esc(L("Str_Rep_Devices", "devices"))}";
                if (refresh.Partial) status += " &middot; <b>" + Esc(L("Str_Rep_RefreshPartial", "Partial refresh")) + "</b>";
            }
            sb.AppendLine($"<p class='meta'>{Esc(L("Str_Rep_Subnet", "Subnet"))} <b>{Esc(subnetText)}</b> &middot; {Esc(L("Str_Rep_Scanned", "Scanned"))} <b>{scannedAt.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture)}</b> &middot; <b>{list.Count}</b> {Esc(L("Str_Rep_Devices", "devices"))}{status}</p>");

            // The report's headers reuse the grid's own column keys, so the two never disagree.
            sb.AppendLine("<div class='tableframe'><div class='tablewrap'><table id='tbl'><thead><tr>");
            // Each header holds a real button, so it takes keyboard focus and sorts on Enter and Space.
            sb.AppendLine($"<th data-type='num'><button type='button' class='sortbtn'>{Esc(L("Str_Col_Ip", "IP Address"))} <span class='arrow' aria-hidden='true'></span></button></th>");
            sb.AppendLine($"<th data-type='text'><button type='button' class='sortbtn'>{Esc(L("Str_Col_Host", "Hostname"))} <span class='arrow' aria-hidden='true'></span></button></th>");
            sb.AppendLine($"<th data-type='text'><button type='button' class='sortbtn'>{Esc(L("Str_Col_Mac", "MAC Address"))} <span class='arrow' aria-hidden='true'></span></button></th>");
            sb.AppendLine($"<th data-type='text'><button type='button' class='sortbtn'>{Esc(L("Str_Col_Vendor", "Vendor"))} <span class='arrow' aria-hidden='true'></span></button></th>");
            sb.AppendLine($"<th data-type='text'><button type='button' class='sortbtn'>{Esc(L("Str_Col_Type", "Type"))} <span class='arrow' aria-hidden='true'></span></button></th>");
            sb.AppendLine($"<th data-type='text'><button type='button' class='sortbtn'>{Esc(L("Str_Col_Ports", "Open Ports"))} <span class='arrow' aria-hidden='true'></span></button></th>");
            sb.AppendLine("</tr></thead><tbody>");
            foreach (var d in list)
            {
                string slug = TypeSlug(d.DeviceType);
                string cls = slug.Length == 0 ? "type" : $"type t-{slug}";
                sb.AppendLine(
                    $"<tr><td class='mono' data-sort='{d.IpSortKey}'>{Esc(d.IpAddress)}</td>" +
                    $"<td>{Esc(d.Hostname)}</td>" +
                    $"<td class='mono'>{Esc(d.MacAddress)}</td>" +
                    $"<td class='vendor'>{Esc(d.Vendor)}</td>" +
                    // The CLASS above keeps the English slug (that is what the CSS matches); only
                    // the visible cell is translated.
                    // Hovering the type shows the same evidence summary as the app's tooltip.
                    $"<td class='{cls}' title='{Esc(RecognitionText.Tooltip(d.Recognition))}'>{Esc(Controls.DeviceTypeConverter.Display(d.DeviceType))}</td>" +
                    // Hovering the ports lists each endpoint and what it answered.
                    $"<td class='mono' title='{Esc(string.Join("\n", DeviceAccess.ForDevice(d).Select(AccessWording.Item)))}'>{Esc(d.OpenPortsDisplay)}</td></tr>");
            }
            sb.AppendLine("</tbody></table></div></div>");

            // The app name stays outside the translated span - it is the link text and a proper noun.
            sb.AppendLine($"<p class='footer'>{Esc(L("Str_Rep_GeneratedBy", "Generated by"))} <a href='{AppInfo.SiteUrl}' target='_blank' rel='noopener'>KillerScan</a> &middot; &copy; 2027 Steve the Killer</p>");
            sb.AppendLine("</div>");

            // Interactivity: theme switcher (persisted) + click-to-sort columns.
            sb.AppendLine("<script>");
            // The swatch TOOLTIPS use the app's own Str_Theme_* names, so a reader who switches
            // theme in the report sees the same words the picker uses. The first element of each
            // row is the CSS class and stays English.
            sb.AppendLine("var THEMES=[" + string.Join(",",
            [
                $"['dark','{Ljs("Str_Theme_Dark", "Dark")}','#3a3a3a']",
                $"['light','{Ljs("Str_Theme_Light", "Light")}','#e8e8e8']",
                $"['black','{Ljs("Str_Theme_Black", "Black")}','#000000']",
                $"['se98','{Ljs("Str_Theme_SE98", "98SE")}','#c0c0c0']",
                $"['trashpolka','{Ljs("Str_Theme_TrashPolka", "Trash Polka")}','#d7263d']",
                $"['exposure','{Ljs("Str_Theme_Exposure", "Exposure")}','#f26727']",
                $"['bruised','{Ljs("Str_Theme_Bruised", "Bruised")}','#4a1f20']",
                $"['mourning','{Ljs("Str_Theme_Mourning", "Mourning")}','#aea3c3']",
                $"['delirium','{Ljs("Str_Theme_Delirium", "Delirium")}','#3e3c50']",
                $"['sepulchre','{Ljs("Str_Theme_Sepulchre", "Sepulchre")}','#454039']",
                $"['decay','{Ljs("Str_Theme_Decay", "Decay")}','#514e48']",
            ]) + "];");
            sb.AppendLine("var sw=document.getElementById('themesw');");
            sb.AppendLine("var CUSTOM_ACCENT={dark:1,light:1,black:1};");
            // The themes that change the whole report with their color keep it under a key each, such as ksBruised. A browser can
            // still have one of the five older themes saved, and that one stays saved until something else is picked.
            sb.AppendLine("var OWN={" + string.Join(",", OwnColors.Select(own => $"{own.Theme}:{{now:'{own.Opens}',key:'ks{char.ToUpperInvariant(own.Theme[0])}{own.Theme.Substring(1)}',dots:{{{own.Dots}}}}}"))
                + "},OLD={blood:'bruised-red',greed:'bruised-green',cyanotic:'bruised-blue',malaise:'delirium-teal',ectoplasm:'delirium-purple'},shownTheme='';");
            sb.AppendLine("function stored(k){try{return localStorage.getItem(k)}catch(e){return null}}");
            sb.AppendLine("function store(k,v){try{localStorage.setItem(k,v)}catch(e){}}");
            sb.AppendLine("for(var o in OWN)if(OWN[o].dots[stored(OWN[o].key)])OWN[o].now=stored(OWN[o].key);");
            sb.AppendLine("var LOGOS=" + (LogoSvg.Value.Length == 0 ? "{}" : LogoTable()) + ";");
            sb.AppendLine("var ACC_NAMES={'#DD504B':'red','#E8962C':'orange','#EAD900':'yellow','#1EA54C':'green','#1FB8A8':'teal','#50AEE8':'blue','#B982E3':'purple','#FF52C9':'magenta'};");
            sb.AppendLine("function updateLogo(){var t=(document.documentElement.className||'').replace('theme-',''),logo=document.getElementById('logo'),wm=document.getElementById('wm'),key=null;if(LOGOS[t])key=t;else if(CUSTOM_ACCENT[t]){var a=null;try{a=localStorage.getItem('ksAccent')}catch(e){}key=t+'-'+(ACC_NAMES[String(a||'').toUpperCase()]||'green');}var c=key&&LOGOS[key];if(!c){logo.style.display='none';wm.style.display='';return;}for(var i=0;i<2;i++)logo.style.setProperty('--lg'+i,c[i]||'0.75');logo.style.display='';wm.style.display='none';}");
            sb.AppendLine("function setTheme(t){var p=(OLD[t]||t).split('-'),own=OWN[p[0]];t=p[0];if(own&&p[1])own.now=p[1];shownTheme=t;document.documentElement.className='theme-'+t+(own?'-'+own.now:'');var k=sw.children;for(var i=0;i<k.length;i++)k[i].className=(k[i].getAttribute('data-t')===t)?'active':'';var ar=document.getElementById('accentrow');ar.style.display=(CUSTOM_ACCENT[t]||own)?'flex':'none';var a=CUSTOM_ACCENT[t]?stored('ksAccent'):null;if(a)document.documentElement.style.setProperty('--accent',a);else document.documentElement.style.removeProperty('--accent');updateLogo();markAccent();}");
            // Only a click is saved. A theme's own color goes along, for the way back to it.
            sb.AppendLine("function keepColor(){var own=OWN[shownTheme];if(own)store(own.key,own.now)}");
            sb.AppendLine("function pickTheme(t){keepColor();setTheme(t);store('ksTheme',t);}");
            sb.AppendLine("THEMES.forEach(function(a){var b=document.createElement('button');b.title=a[1];b.setAttribute('data-t',a[0]);b.style.background=a[2];b.onclick=function(){pickTheme(a[0])};sw.appendChild(b);});");
            // Accent picker (ROYGBIV, matching the app) - overrides --accent and persists.
            sb.AppendLine("var ACCENTS=[" + string.Join(",",
            [
                $"['#DD504B','{Ljs("Str_Accent_Red", "Red")}']",
                $"['#E8962C','{Ljs("Str_Accent_Orange", "Orange")}']",
                $"['#EAD900','{Ljs("Str_Accent_Yellow", "Yellow")}']",
                $"['#1ea54c','{Ljs("Str_Accent_Green", "Green")}']",
                $"['#1FB8A8','{Ljs("Str_Accent_Teal", "Teal")}']",
                $"['#50AEE8','{Ljs("Str_Accent_Blue", "Blue")}']",
                $"['#B982E3','{Ljs("Str_Accent_Purple", "Purple")}']",
                $"['#FF52C9','{Ljs("Str_Accent_Magenta", "Magenta")}']",
            ]) + "];");
            sb.AppendLine("var asw=document.getElementById('accentsw');");
            sb.AppendLine("function accentName(c){return ACC_NAMES[c.toUpperCase()]}");
            sb.AppendLine("function markAccent(){var own=OWN[shownTheme],c=own?'':stored('ksAccent'),k=asw.children;for(var i=0;i<k.length;i++){var d=k[i].getAttribute('data-c'),n=accentName(d);k[i].className=(own?n===own.now:d===c)?'active':'';k[i].style.background=own?own.dots[n]:d;}}");
            sb.AppendLine("function setAccent(c){if(OWN[shownTheme]){setTheme(shownTheme+'-'+accentName(c));keepColor();store('ksTheme',shownTheme);}else{store('ksAccent',c);setTheme(shownTheme);}}");
            sb.AppendLine("ACCENTS.forEach(function(a){var b=document.createElement('button');b.title=a[1];b.setAttribute('data-c',a[0]);b.style.background=a[0];b.onclick=function(){setAccent(a[0])};asw.appendChild(b);});");
            sb.AppendLine("var saved=stored('ksTheme');");
            sb.AppendLine($"setTheme(saved||'{current}');");
            sb.AppendLine("var tbl=document.getElementById('tbl'),tb=tbl.tBodies[0],sortCol=-1,sortDir=1;");
            sb.AppendLine("var ths=tbl.tHead.rows[0].cells;");
            sb.AppendLine("for(var c=0;c<ths.length;c++){(function(i){ths[i].onclick=function(){");
            sb.AppendLine("sortDir=(sortCol===i)?-sortDir:1;sortCol=i;var num=ths[i].getAttribute('data-type')==='num';");
            sb.AppendLine("var rows=Array.prototype.slice.call(tb.rows);rows.sort(function(a,b){var x,y;if(num){x=parseFloat(a.cells[i].getAttribute('data-sort'))||0;y=parseFloat(b.cells[i].getAttribute('data-sort'))||0;}else{x=a.cells[i].innerText.toLowerCase();y=b.cells[i].innerText.toLowerCase();}return (x>y?1:x<y?-1:0)*sortDir;});");
            sb.AppendLine("for(var r=0;r<rows.length;r++)tb.appendChild(rows[r]);");
            sb.AppendLine("for(var h=0;h<ths.length;h++){ths[h].getElementsByClassName('arrow')[0].textContent='';ths[h].removeAttribute('aria-sort');}");
            sb.AppendLine("ths[i].setAttribute('aria-sort',sortDir>0?'ascending':'descending');");
            sb.AppendLine("ths[i].getElementsByClassName('arrow')[0].textContent=sortDir>0?'\\u25B2':'\\u25BC';};})(c);}");
            sb.AppendLine("</script>");
            sb.AppendLine("</body></html>");

            return sb.Replace("\r\n", "\n").ToString();   // a browser needs no more, and a report goes out by email
        }

        // ---- Report palette data (the in-report theme switcher embeds every app theme) ----
        private readonly struct ReportTheme(string key, string bg, string surface, string pane, string accent,
                                            string text, string muted, string border, string hover)
        {
            public readonly string Key = key, Bg = bg, Surface = surface, Pane = pane, Accent = accent,
                                   Text = text, Muted = muted, Border = border, Hover = hover;
        }

        private static readonly ReportTheme[] ReportThemes =
        [
            new("dark",     "#1c1c1c", "#333333", "#3a3a3a", "#1ea54c", "#e0e0e0", "#a0a0a0", "#2e2e2e", "#404040"),
            new("light",    "#dcdcdc", "#f0f0f0", "#c8c8c8", "#1b5e20", "#1a1a1a", "#555555", "#b0b0b0", "#b2b2b2"),
            new("black",    "#000000", "#0d0d0d", "#161616", "#00ff66", "#ffffff", "#cccccc", "#2a2a2a", "#242424"),
            new("bruised-red",     "#240c0d", "#2c1012", "#4c2328", "#e8485a", "#fffde8", "#f8c99e", "#723838", "#54201f"),
            new("bruised-orange",  "#310e00", "#421600", "#642500", "#f7873f", "#fffde8", "#f8c99e", "#8c3700", "#7b3000"),
            new("bruised-yellow",  "#211a00", "#2e2500", "#483a00", "#f3d83f", "#fffde8", "#f0dc78", "#665300", "#594900"),
            new("bruised-green",   "#002115", "#002e1c", "#00462d", "#3fbf6f", "#fffde8", "#e0d49a", "#1a6444", "#00593a"),
            new("bruised-teal",    "#001e1f", "#002a2c", "#004143", "#35baba", "#fffde8", "#e0d49a", "#006366", "#00585b"),
            new("bruised-blue",    "#001a28", "#00263a", "#003a5a", "#3aa0d8", "#fffde8", "#e0d49a", "#2c5a86", "#0a5478"),
            new("bruised-purple",  "#200f31", "#2d1744", "#452566", "#b267f5", "#fffde8", "#e0d49a", "#66408f", "#5c3584"),
            new("bruised-magenta", "#2d091f", "#3e0f2c", "#5e1844", "#ed58a9", "#fffde8", "#f8c99e", "#863265", "#7b275b"),
            new("decay",    "linear-gradient(90deg,#3b3f46 0%,#50564b 100%)", "#514e48", "#403f3b", "#8fa88d", "#f2f4f3", "#d8cfb5", "#5c554c", "#5f6258"),
            new("delirium-red",     "linear-gradient(90deg,#641d25 0%,#2f2853 100%)", "#3e3c50", "#343344", "#dd8500", "#f4f4f0", "#d7d7cf", "#5c527d", "#312958"),
            new("delirium-orange",  "linear-gradient(90deg,#6e3a0c 0%,#182c52 100%)", "#343e50", "#2b3546", "#35d3c6", "#f4f4f0", "#d7d7cf", "#4a5b78", "#182c52"),
            new("delirium-yellow",  "linear-gradient(90deg,#73510a 0%,#47234f 100%)", "#443b4a", "#3b3241", "#8ccdff", "#f4f4f0", "#d7d7cf", "#715777", "#47234f"),
            new("delirium-green",   "linear-gradient(90deg,#0e4b31 0%,#522d16 100%)", "#35433d", "#2c3a34", "#ff8269", "#f4f4f0", "#d7d7cf", "#7c5f4e", "#522d16"),
            new("delirium-teal",    "linear-gradient(90deg,#563343 0%,#365b58 100%)", "#3f4947", "#343b3d", "#ffb199", "#f2f4f3", "#d8cfb5", "#394742", "#4b5b57"),
            new("delirium-blue",    "linear-gradient(90deg,#17326f 0%,#561430 100%)", "#41384f", "#382f45", "#ff93c4", "#f4f4f0", "#d7d7cf", "#7f4d5e", "#561430"),
            new("delirium-purple",  "linear-gradient(90deg,#5e1764 0%,#004a4c 100%)", "#314548", "#293c3f", "#ead900", "#f4f4f0", "#d7d7cf", "#096366", "#25232c"),
            new("delirium-magenta", "linear-gradient(90deg,#6e144c 0%,#40430f 100%)", "#404335", "#373a2c", "#c6f135", "#f4f4f0", "#d7d7cf", "#6e7250", "#40430f"),
            Sepulchre("red",     "#713a39", "#ec7c7a", "#763f3e"),
            Sepulchre("orange",  "#783900", "#f57b00", "#7d3e05"),
            Sepulchre("yellow",  "#5f4900", "#e2c200", "#644e05"),
            Sepulchre("green",   "#355538", "#62ad6c", "#3a5a3d"),
            Sepulchre("teal",    "#2c5458", "#4faaa8", "#2d595d"),
            Sepulchre("blue",    "#334e71", "#6b9fe4", "#385376"),
            Sepulchre("purple",  "#53436e", "#ac8de2", "#584873"),
            Sepulchre("magenta", "#683c56", "#de7db7", "#6d415b"),
            // The table's headings have the page's color, except in lavender.
            new("mourning-red",     "#d197a1", "var(--bg)", "#5e5455", "#003e3e", "#2a181b", "#372427", "#936870", "#4e4244"),
            new("mourning-orange",  "#dba682", "var(--bg)", "#5d544f", "#004365", "#291a10", "#36261c", "#9d755a", "#4d433d"),
            new("mourning-yellow",  "#dbcd88", "var(--bg)", "#58564e", "#663f8b", "#221e0d", "#2e2a19", "#a29863", "#47453b"),
            new("mourning-green",   "#9cb999", "var(--bg)", "#525851", "#642560", "#162214", "#222e20", "#6d836b", "#3f473f"),
            new("mourning-teal",    "#99cec2", "var(--bg)", "#4e5856", "#842f28", "#0c231f", "#182f2b", "#6e968d", "#3b4745"),
            new("mourning-blue",    "#9ec5e1", "var(--bg)", "#50575d", "#802848", "#10202b", "#1c2c38", "#718fa4", "#3d464d"),
            new("mourning-purple",  "#69607c", "#aea3c3", "#5f5c66", "#ffddd2", "#ffffff", "#f3f0f8", "#9085a9", "#4d4954"),
            new("mourning-magenta", "#c89ec3", "var(--bg)", "#5c545b", "#004424", "#261925", "#332531", "#8e6f8a", "#4b424a"),
            new("se98",     "#c0c0c0", "#c0c0c0", "#ffffff", "#000080", "#000000", "#404040", "#808080", "#c0c0c0"),
            // Trash Polka: Dark's surfaces on a black ground, with its blood-red ink as the accent.
            new("trashpolka","#000000", "#333333", "#3a3a3a", "#d7263d", "#f2f2f2", "#bdbdbd", "#2e2e2e", "#404040"),
            new("exposure", FilmBackground, "#261812", "#1d120e", "#f26727", "#f6ead8", "#c9b698", "#42291f", "#3e261c"),
        ];

        // Only the right end of the window, the accent and the row under the mouse follow Sepulchre's color.
        private static ReportTheme Sepulchre(string color, string end, string accent, string hover) =>
            new("sepulchre-" + color, $"linear-gradient(90deg,#25282b,{end})", "#454039", "#3a352f", accent, "#f4f4f0", "#d7d7cf", "#4d3d2b", hover);

        private static readonly string[] TypeSlugs =
        ["router","windows","printer","switch","hypervisor","nas","iot","server","linux","dns","ha","mobile","camera","smarttv","media"];

        // The colors of the device types in every theme, in the order of TypeSlugs and as the app's own theme files have them. Sepulchre's
        // eight colors have one table, so they have one set.
        private static readonly Dictionary<string, string> TypeColors = new()
        {
            ["dark"] = "#ffb201 #88beff #ffa8c9 #e3e3e3 #ffa295 #6ae3a1 #ef9cff #ffa566 #f5e66f #70dcff #81f5c6 #bbb8fe #ffd98f #fbd6ff #a7e7ff",
            ["light"] = "#7b3f00 #003e80 #671d41 #4e4e4e #750014 #005d23 #54006e #702400 #5a5100 #00576e #005e37 #382e89 #6c4b00 #6d386e #00475f",
            ["black"] = "#ffa101 #50adff #ff91bc #d8d8d8 #ff7170 #01e98b #ef6fff #ff8d50 #f1d900 #04ceff #01f7b4 #a9a4ff #ffc433 #feb7ff #73dbff",
            ["se98"] = "#894a01 #1d5fb0 #9c3f66 #5a5a5a #b02a2a #1a703f #6a2a9c #af3b00 #6b641b #1a6a8c #1e7049 #4040a8 #825a03 #864a86 #0167a0",
            ["bruised-green"] = "#febb37 #79c0ff #fea2c5 #e7e4d8 #fea296 #2ef893 #e2a0ff #fea566 #efea5f #61d9f5 #4aceb0 #b5beff #ffdc82 #ffd6fe #95e8ff",
            ["bruised-red"] = "#fea607 #81abfe #f58fb3 #ddd3c7 #ff8a80 #6ed48d #e985fe #fe8f4d #f4d04f #74c6e8 #81e5b1 #bfb2fe #ffc776 #ffbef3 #94d8fc",
            ["bruised-blue"] = "#ffb749 #71b8ff #e89ebf #ddddd4 #fe968f #47e0a2 #ea92ff #fe9b63 #e8e071 #38d3fe #5ff2c6 #afb4fe #fed988 #f8ceff #86dbff",
            ["bruised-purple"] = "#fea60d #7cb3fe #ea98bc #e4d8cd #ff938d #38c97c #e98cff #fe985e #edd978 #50cfff #8ff5da #b5aefe #ffcf8a #fecbfe #99dfff",
            ["bruised-orange"] = "#ffb301 #8cbbfe #fe99b9 #e9ddd6 #ff9a8b #4ad171 #f192fe #ff9f5a #ffe34a #7ed1eb #93ffe2 #c4bcfe #fed27a #ffcaf3 #a3e2fb",
            ["bruised-teal"] = "#ffb120 #73bdff #f1a1c1 #dae3df #ff9d92 #12d26f #ef95ff #ffbe90 #ebe470 #4edbfe #65feda #afb8ff #fed77a #fcd2fe #92e5ff",
            ["bruised-yellow"] = "#fdb003 #87bffe #fe9ebd #ebe2d9 #ffa292 #4ee179 #eb9dfe #fec291 #f7e76d #73d6ed #85ffdf #c0c1ff #ffcf0a #ffd1f6 #99e8ff",
            ["bruised-magenta"] = "#fda737 #82b0fd #d3a0b8 #e2d6ca #ff8e90 #6ec089 #f086ff #ff9566 #f2d563 #6dd1fe #3affd6 #bcb0ff #fec97e #ffc8fe #a7e0ff",
            ["decay"] = "#fcb650 #8bc2f9 #dda6b7 #dee0d8 #fe9a89 #8fd3a3 #dc9df2 #facbac #e4dfa0 #8bccd8 #a8e6c5 #bec2f2 #ffd97d #ffd6fd #a4e1f1",
            ["mourning-green"] = "#feca24 #9ed9ff #ffc1d3 #f2f5f0 #ffd3c5 #baeccb #dbcbf6 #fec78c #fbfa50 #b5f8fe #0cffad #cedeff #fbf1ba #ffb9ff #45e7fa",
            ["mourning-red"] = "#ffc822 #9ed6ff #ffbfd2 #f8f8f2 #ffd2c5 #b9e7c8 #e1cefb #fec58c #fdf740 #c1f6fd #27ffb5 #c1d0f2 #fdefb5 #ffb8fe #69e3f3",
            ["mourning-blue"] = "#ffc81d #9dd7fd #ffbfd1 #fbf9f3 #f4c9bb #b4e7c5 #dac9f7 #fec58b #fcf94a #c1f6fc #0effad #cedeff #f9eeb6 #ffb9fe #55e5f6",
            ["mourning-purple"] = "#fdd782 #bee0ff #ffcfd8 #fafdf5 #ffe0d6 #69feaa #fecafe #fed3ac #f6ffbb #6fedff #c2ffe8 #dfe3ff #ffda18 #edd1ff #b5eefd",
            ["mourning-orange"] = "#fec81e #a0d7fe #ffbed1 #fdfdf6 #ffd2c4 #b9eaca #e3d0fd #fdc48a #faf741 #c1f7fe #47ffa4 #c2d0f1 #fcefb4 #ffb8fe #71e2ef",
            ["mourning-teal"] = "#fec81e #a0d6fe #ffbfd3 #fcfaf2 #f2c6ba #bbebcc #dac9f4 #fec48b #fdf93b #c0f6fe #10feb4 #ceddfe #feefb4 #ffb9fe #69e8f9",
            ["mourning-yellow"] = "#ffc906 #a0dafe #fec0d4 #fcfef6 #ffd2c4 #b0debf #dacaf6 #fec68b #faf83f #b3f8fd #57ffa8 #cedeff #fdf0b5 #ffbaff #49e5f5",
            ["mourning-magenta"] = "#fec82b #9ed6ff #febed2 #fefcf4 #ffd2c6 #b9e5c8 #d9c8f6 #fec38c #fcf739 #c1f6ff #35feb7 #cedeff #fdeeb2 #feb7fe #70e3f1",
            ["sepulchre"] = "#feb14d #90c3fa #e2aab9 #e5e1db #ff9b89 #96d7a7 #e29bf2 #ffceaf #ebe19e #92d3e1 #b0e9c9 #b7b8e9 #fed376 #fed6fe #abe7f9",
            ["delirium-green"] = "#ffaa05 #87b8ff #ff98bc #e3ded6 #ff9a90 #5ae18e #ef93ff #ff9e61 #fadd4f #69cff4 #75f4ba #bbb2ff #ffc967 #ffb9f4 #96deff",
            ["delirium-red"] = "#ffaf03 #7eb6ff #fc96b7 #e1dad3 #ff9687 #54df88 #f68aff #ff9954 #f5d92e #63ccec #67f0b0 #bab5ff #ffd06f #ffc5f5 #8adffe",
            ["delirium-blue"] = "#ffa93d #7eb2ff #fa93bd #ddd9d1 #ff9092 #54dc92 #e88dff #ff9565 #f3d754 #61c9f4 #6df0bc #b6adff #ffc96e #ffb5fa #8ed9ff",
            ["delirium-purple"] = "#ffb802 #7dbdff #fe9eba #e8dfd7 #ff9f8c #50e78d #fb91ff #ffa35a #f8e326 #5ed4f1 #66f9b6 #b8b9ff #ffd773 #ffcdf8 #8de5ff",
            ["delirium-orange"] = "#ffb442 #6fb7ff #f19bbf #dadbd4 #ff948f #28e193 #e194ff #ff9b63 #e8dd56 #4ad0f6 #45f5be #aab2ff #ffd268 #fabcff #84dfff",
            ["delirium-teal"] = "#ffa70c #7ab2ff #f891b9 #dad7d2 #ff9088 #4fdc8c #e78cff #ff9457 #f0d648 #62cbef #62ecb2 #b6b1ff #ffcb6a #ffc5f7 #8cdcfe",
            ["delirium-yellow"] = "#ffb44e #77b8ff #f29fc3 #deddd7 #ff9695 #33e299 #e893ff #ff9b6a #ecde5f #49d0fd #58f5c3 #abaeff #ffd375 #fbbeff #88dcff",
            ["delirium-magenta"] = "#ffb112 #78bdff #fba0ba #e5dfd4 #ff9d8f #3fe68a #e99aff #ffa160 #f2e338 #5bd6f1 #60f9b7 #b5baff #ffd365 #ffbff9 #8ce7ff",
            ["trashpolka"] = "#ffb800 #7dc2ff #ffa0c1 #eaeaea #ffa496 #01f596 #f39cff #ffa864 #ffee05 #02d8ff #36ffbf #b5b5ff #ffd964 #ffd4fb #77e4ff",
            ["exposure"] = "#fe9c14 #83a5e9 #dd8a9f #d1c4bb #ff6863 #81bf89 #d27cd8 #ea976f #dfc062 #78b5c7 #95cea8 #b2a9d8 #fec070 #f9b5e6 #8fc6dd",
        };

        /// <summary>Per-theme type color map, the same as in the app.</summary>
        private static Dictionary<string, string> TypeMapFor(string themeKey)
        {
            string[] colors = TypeColors[themeKey.StartsWith("sepulchre-", StringComparison.Ordinal) ? "sepulchre" : themeKey].Split(' ');
            return TypeSlugs.Select((slug, at) => (slug, color: colors[at])).ToDictionary(one => one.slug, one => one.color);
        }

        /// <summary>Maps a device type to its color-slug (matches the in-app Type* keys).</summary>
        private static string TypeSlug(string? type) => type switch
        {
            "Router"          => "router",
            "Windows"         => "windows",
            "Windows Server"  => "windows",
            "Printer"         => "printer",
            "Switch/AP"       => "switch",
            "Apple Device"    => "switch",
            "Apple TV"        => "switch",
            "Hypervisor"      => "hypervisor",
            "NAS"             => "nas",
            "IoT"             => "iot",
            "Server"          => "server",
            "Linux/SSH"       => "linux",
            "DNS Server"      => "dns",
            "Home Assistant"  => "ha",
            "Mobile"          => "mobile",
            "Camera"          => "camera",
            "Smart TV"        => "smarttv",
            "Media Streamer"  => "media",
            _                 => ""
        };

        private static string Esc(string? s) => System.Net.WebUtility.HtmlEncode(s ?? "");
    }
}
