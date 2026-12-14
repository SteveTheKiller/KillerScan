using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Media;

// KillerScan's own PowerShell prompt: where the script lives, and how it reaches a shell.
//
// PowerShell loads $PROFILE first and only then runs anything passed on the command line, so
// dot-sourcing the script from -Command lands AFTER the user's profile and its prompt wins -
// inside KillerScan and nowhere else. No file the user maintains is written to, and their
// Windows Terminal, VS Code and any pwsh they start themselves are untouched.
//
// The unpacked copy is the USER'S. It is written once and never overwritten, because the whole
// point of shipping a snippet rather than a compiled-in prompt is that it can be edited. A
// newer KillerScan drops its version beside it as KillerPrompt.default.ps1, so an upgrade can
// be diffed and taken deliberately instead of arriving as a silent stomp on a customization.
//
// Deliberately PowerShell only. cmd's prompt is a PROMPT environment string with no way to run
// code per line, so it cannot show a branch, an exit code or a duration - a cmd prompt would be
// a different, much poorer feature wearing the same name.
namespace KillerScan.Shell
{
    public partial class MainWindow
    {
#if NET48
        private const string PromptResource = "KillerScan.Terminal.KillerPrompt.ps1", PromptType = ".ps1";
#else
        private const string PromptResource = "KillerScan.Terminal.KillerPrompt.bash", PromptType = ".bash";
#endif

        /// <summary>The user's copy, editable in place and never overwritten by an upgrade.</summary>
        internal static string PromptScriptPath => Path.Combine(PromptDir, "KillerPrompt" + PromptType);

        /// <summary>The shipped copy, refreshed on every launch so it always matches the exe.</summary>
        private static string PromptDefaultPath => Path.Combine(PromptDir, "KillerPrompt.default" + PromptType);

        private static string PromptDir => Path.Combine(KillerScan.Services.AppDataFolder.Path, "prompt");

        /// <summary>
        /// Every prompt KillerScan has shipped, as <see cref="PromptHash"/> values. A user copy
        /// that matches one was never edited, so it is not a customization to protect: it takes
        /// the current version, and a prompt fix (the 1.9.0 hooks guard, the 1.9.2 filter guard)
        /// reaches it. Add the new hash whenever KillerPrompt.ps1 changes; a test checks it.
        /// </summary>
        internal static readonly System.Collections.Generic.HashSet<string> ShippedPromptHashes = new(StringComparer.OrdinalIgnoreCase)
        {
            "f0612148e5b73f04a86015fb8644d38da7134d72bff942ccdb9edfb4f442fa35", // 1.7.0
            "0588587c957fa6e13670fb3399646d08ca4cef83099ea8cb91bc73953adab04c", // 1.9.0: fsmonitor and hooks off
            "ee1bf09388e15728befd2a94655520b612c038973a43cf02de9c0bc37889613c", // 1.9.2: no status in repos that bring filters or includes
        };

        private static bool IsUneditedOlderPrompt(string current, string shipped)
        {
            string hash = PromptHash(current);
            return ShippedPromptHashes.Contains(hash) && hash != PromptHash(shipped);
        }

        /// <summary>SHA-256 of the script text, ignoring a byte order mark and CRLF versus LF.</summary>
        internal static string PromptHash(string text)
        {
            string normal = text.TrimStart('﻿').Replace("\r\n", "\n");
            using var sha = System.Security.Cryptography.SHA256.Create();
            var sb = new StringBuilder(64);
            foreach (byte b in sha.ComputeHash(Encoding.UTF8.GetBytes(normal))) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }

        // ═══════════════════════════════════════════════════════════
        //  UNPACK
        // ═══════════════════════════════════════════════════════════
        /// <summary>
        /// Make sure the script is on disk. Safe to call repeatedly; only the reference copy is
        /// rewritten after the first run.
        /// </summary>
        internal static void EnsurePromptScript()
        {
            try
            {
                Directory.CreateDirectory(PromptDir);

                string shipped = ReadResource();
                if (shipped.Length == 0) return;

                // Always current, so "what changed in this version" has an
                // answer without needing the exe unpacked again.
                WriteIfDifferent(PromptDefaultPath, shipped);

                // The user's copy, only if it is not there or is an older shipped prompt nobody
                // edited. An edit survives every upgrade.
                if (!File.Exists(PromptScriptPath) || IsUneditedOlderPrompt(File.ReadAllText(PromptScriptPath), shipped))
                    File.WriteAllText(PromptScriptPath, shipped, PromptEncoding);
            }
            catch { /* no prompt is a cosmetic loss; never let it stop a shell opening */ }
        }

        // A BOM on the way out, unlike everywhere else in this project: PowerShell 5.1 reads a
        // BOM-less file as the system ANSI codepage, which turns every box-drawing and powerline
        // glyph in the script into mojibake. 7 defaults to UTF-8 and does not care either way.
        // Bash would read a BOM as part of the first command.
        private static readonly UTF8Encoding PromptEncoding = new(PromptType == ".ps1");

        private static void WriteIfDifferent(string path, string content)
        {
            try
            {
                if (File.Exists(path) && File.ReadAllText(path) == content) return;
                File.WriteAllText(path, content, PromptEncoding);
            }
            catch { }
        }

        private static string ReadResource(string name = PromptResource)
        {
            try
            {
                using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
                if (s == null) return string.Empty;
                using var r = new StreamReader(s, Encoding.UTF8);
                return r.ReadToEnd();
            }
            catch { return string.Empty; }
        }

#if NET48
        // ═══════════════════════════════════════════════════════════
        //  INJECTION
        // ═══════════════════════════════════════════════════════════
        /// <summary>
        /// The arguments that dot-source the script, or an empty string when the prompt is
        /// switched off or the file is missing.
        /// </summary>
        /// <remarks>
        /// -NoExit is what keeps the shell interactive after the command runs; without it
        /// PowerShell would dot-source the script and immediately exit, closing the tab.
        /// </remarks>
        /// <param name="then">
        /// A command to run once the prompt is in place, or null for a bare shell. It rides
        /// inside the same -Command as the prompt, because PowerShell takes only one. Callers
        /// pass shell text they built themselves; anything carrying user input goes to
        /// TerminalControl.Start as its own executable instead, never through here.
        /// </param>
        /// <param name="token">The terminal's PromptToken, carried by the ready-prompt mark.</param>
        internal static string PromptArgs(string? then, string token)
        {
            string tail = string.IsNullOrEmpty(then) ? string.Empty : "; " + then;
            bool customPrompt = Environment.GetEnvironmentVariable("KS_PROMPT") != "0";
            if (customPrompt) EnsurePromptScript();
            WritePromptPalette();

            // Single quotes inside the double-quoted -Command argument, so a path containing a
            // space needs no further escaping. A literal single quote in the path is doubled,
            // which is how PowerShell escapes one inside a single-quoted string.
            string safe = PromptScriptPath.Replace("'", "''");

            // AFTER the script (and the $PROFILE before it) has settled on a prompt, wrap
            // whichever function won with a cwd reporter: an OSC 9;9 per render is what lets the
            // terminal's reported directory follow a cd (TerminalBuffer.OscDispatch case 9).
            // Wrapped HERE rather than inside KillerPrompt.ps1
            // because the user's unpacked copy is never overwritten - a fix in the .ps1 would
            // reach no existing install - and because it has to survive a fully custom prompt
            // too. FileSystem-only: a registry or cert location must not become the tab's
            // RootPath. No double quotes anywhere in the wrapper - it lives inside the
            // double-quoted -Command - and [string][char]27 rather than [char]27 first, because
            // char + multi-char string throws under PowerShell's char arithmetic.
            if (token.Length == 0 || !token.All(Uri.IsHexDigit)) throw new ArgumentException("The prompt token must be hexadecimal.", nameof(token));
            string wrap =
                "$script:KSCwdInner = $function:prompt; " +
                "function prompt { $q = & $script:KSCwdInner; $l = Get-Location; " +
                "if ($l.Provider.Name -eq 'FileSystem') " +
                "{ $q = [string][char]27 + ']9;9;' + $l.ProviderPath + [char]7 + $q }; " +
                "$q + [string][char]27 + ']133;B;" + token + "' + [char]7 }";

            string setup = "$env:KS_STATE = '" + PromptPalettePath.Replace("'", "''") + "'; ";
            if (customPrompt && File.Exists(PromptScriptPath)) setup += ". '" + safe + "'; ";
            return " -NoExit -Command \"" + setup + wrap + tail + "\"";
        }

#endif
        internal static string PromptPalettePath => Path.Combine(PromptDir, "palette-" +
            System.Diagnostics.Process.GetCurrentProcess().Id + ".txt");

        private static bool _palettesSwept;

        /// <summary>
        /// Deletes palette files left by KillerScan processes that have exited. Each running copy
        /// writes its own palette-&lt;pid&gt;.txt and nothing removes it, so without this the folder
        /// gains a file per launch. A file is kept only while its PID is a KillerScan process that
        /// started before the file was last written, so a reused PID does not keep a stale file.
        /// </summary>
        internal static void SweepPromptPalettes(string directory, int self, Func<int, DateTime?> killerScanStartUtc)
        {
            string[] files;
            try { files = Directory.GetFiles(directory, "palette-*.txt"); }
            catch (IOException) { return; }
            catch (UnauthorizedAccessException) { return; }
            foreach (string file in files)
            {
                string id = Path.GetFileNameWithoutExtension(file).Substring("palette-".Length);
                if (!int.TryParse(id, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int pid) || pid == self) continue;
                try
                {
                    DateTime? started = killerScanStartUtc(pid);
                    if (started is { } start && start <= File.GetLastWriteTimeUtc(file)) continue;
                    File.Delete(file);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        private static DateTime? KillerScanStartUtc(int pid)
        {
            try
            {
                using var process = System.Diagnostics.Process.GetProcessById(pid);
                // By product name, not file name: a second download saved as "KillerScan (1).exe"
                // is still KillerScan, and its palette is live.
                bool killerScan = string.Equals(process.ProcessName, "KillerScan", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(process.MainModule?.FileVersionInfo.ProductName, "KillerScan", StringComparison.OrdinalIgnoreCase);
                return killerScan ? process.StartTime.ToUniversalTime() : null;
            }
            catch (ArgumentException) { return null; }               // not running
            catch (InvalidOperationException) { return null; }       // exited while being read
            catch (System.ComponentModel.Win32Exception) { return DateTime.MinValue; }   // another user's: keep
        }

        internal static void WritePromptPalette()
        {
            var palette = Terminal.TerminalPalette.For(Terminal.TerminalSkin.Default);
            static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";
            try
            {
                Directory.CreateDirectory(PromptDir);
                if (!_palettesSwept)
                {
                    _palettesSwept = true;
                    SweepPromptPalettes(PromptDir, System.Diagnostics.Process.GetCurrentProcess().Id, KillerScanStartUtc);
                }
                WriteIfDifferent(PromptPalettePath, "ACCENT=" + Hex(palette.Cursor) +
                    "\nFG=" + Hex(palette.Foreground) + "\nMUTED=" + Hex(palette.Ansi[7]) +
                    "\nDIM=" + Hex(palette.Ansi[8]) + "\nOK=" + Hex(palette.Ansi[2]) +
                    "\nWARN=" + Hex(palette.Ansi[3]) + "\n");
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

    }
}
