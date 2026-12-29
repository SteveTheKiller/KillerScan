using System;
using System.Linq;
using System.Text;
using KillerScan.Terminal;

internal static class TerminalUnicodeTests
{
    internal static void Run()
    {
        // The prompt's arrow continues its accent block, so it skips the contrast lift text gets (KillerShell's rule).
        _ = System.IO.Packaging.PackUriHelper.UriSchemePack;   // registers pack:// for ThemeManager's theme URIs
        var palette = TerminalPalette.For(TerminalSkin.Default);
        var accent = System.Windows.Media.Color.FromRgb(0x2A, 0x8C, 0x8C);
        var pane = System.Windows.Media.Color.FromRgb(0x3A, 0x3A, 0x3A);   // Trash Polka's pane, under the 4:1 guard
        Require(palette.Readable(accent, pane, 0xE0B0) == accent && palette.Readable(accent, pane, 0xE0D4) == accent,
            "Powerline separators keep the segment's color.");
        Require(palette.Readable(accent, pane, 'a') != accent && palette.Readable(accent, pane, 0xE0A0) != accent,
            "Text and the branch mark on the pane are still lifted.");
        foreach (var item in new[] {
            (Text: "abc", Width: 3), (Text: "e\u0301X", Width: 2),
            (Text: "\u4e2dX", Width: 3), (Text: "\U0001f680X", Width: 3),
            (Text: "\u2764\ufe0fX", Width: 3), (Text: "\U0001f469\u200d\U0001f4bbX", Width: 3),
            (Text: "\U0001f1fa\U0001f1f8X", Width: 3), (Text: "\U0001f44d\U0001f3fdX", Width: 3) })
        {
            var buffer = new TerminalBuffer(12, 3); var parser = new VtParser(buffer);
            byte[] bytes = Encoding.UTF8.GetBytes(item.Text);
            foreach (byte value in bytes) parser.Feed(new[] { value }, 1);
            Require(buffer.CursorCol == item.Width, "Wrong column for " + item.Text + ": " + buffer.CursorCol);
        }
        var boundary = new TerminalBuffer(4, 3); var feed = new VtParser(boundary);
        Write(feed, "abc\u4e2dX");
        Require(boundary.CursorRow == 1 && boundary.CursorCol == 3, "Wide text wraps before the last single column.");
        var combining = new TerminalBuffer(4, 3); var combiningFeed = new VtParser(combining);
        Write(combiningFeed, "abce\u0301X");
        Require(combining.CursorRow == 1 && combining.CursorCol == 1, "Combining text attaches before pending wrap.");
        Require(combining.LineAt(0)[3].Text == "e\u0301", "Mark remains in the preceding cluster.");
        var promoted = new TerminalBuffer(4, 3); var promotedFeed = new VtParser(promoted);
        Write(promotedFeed, "abc\u2764\ufe0fX");
        Require(promoted.CursorRow == 1 && promoted.CursorCol == 3 && promoted.LineAt(1)[0].Text == "\u2764\ufe0f", "Emoji promotion wraps its complete cluster.");
        // CSI with a >, = or < prefix is a different command from the bare one: vim's modifyOtherKeys
        // request (CSI > 4 ; 1 m) is not SGR, and a secondary or tertiary DA query is not a primary one.
        var prefixed = new TerminalBuffer(8, 3); var prefixedFeed = new VtParser(prefixed);
        int replies = 0; prefixed.Respond += _ => replies++;
        Write(prefixedFeed, "\u001b[>4;1m\u001b[>c\u001b[=c\u001b[<1Ja");
        Require(prefixed.LineAt(0)[0].Flags == 0 && replies == 0 && prefixed.CursorCol == 1,
            "A prefixed CSI is ignored instead of running as the bare command: flags " + prefixed.LineAt(0)[0].Flags + ", replies " + replies);
        var edits = new TerminalBuffer(8, 3); var editFeed = new VtParser(edits);
        Write(editFeed, "\u4e2dX\u001b[1;2HZ");
        Require(edits.LineAt(0)[0].Ch == 0 && edits.LineAt(0)[1].Ch == 'Z' && edits.LineAt(0)[2].Ch == 'X', "Overwriting a continuation clears its whole former cluster.");
        Write(editFeed, "\u001b[2J\u001b[H\u4e2dX\u001b[H\u001b[@");
        var current = edits.LineAt(edits.ScrollbackCount);
        Require(current[1].Text == "\u4e2d" && current[2].Ch == -1 && current[3].Ch == 'X', "Insertion shifts a complete wide character.");
        Write(editFeed, "\u001b[1;3H\u001b[X");
        Require(current[1].Ch == 0 && current[2].Ch == 0 && current[3].Ch == 'X', "Erase clears both halves without erasing neighbors.");
        var resize = new TerminalBuffer(8, 3); var resizeFeed = new VtParser(resize);
        Write(resizeFeed, "\U0001f469\u200d\U0001f4bb e\u0301\u4e2d");
        resize.Resize(4, 3); resize.Resize(8, 3);
        Require(resize.LineAt(0)[0].Text == "\U0001f469\u200d\U0001f4bb" && resize.LineAt(0)[3].Text == "e\u0301", "Resize preserves clusters and hidden columns.");
        var replacement = new TerminalBuffer(8, 3); replacement.ImportHistory(resize);
        Require(replacement.LineAt(0)[0].Text == resize.LineAt(0)[0].Text, "Shell replacement retains clusters.");
        var pending = new TerminalBuffer(4, 2); var pendingFeed = new VtParser(pending);
        Write(pendingFeed, "abcd"); pending.Resize(8, 2); Write(pendingFeed, "X");
        Require(pending.CursorRow == 0 && pending.CursorCol == 5 && pending.LineAt(0)[4].Ch == 'X', "Widening resolves pending wrap to the next column.");
        var repeat = new TerminalBuffer(8, 2); var repeatFeed = new VtParser(repeat);
        Write(repeatFeed, "\u4e2d\u001b[2b");
        Require(repeat.CursorCol == 6 && repeat.LineAt(0)[4].Text == "\u4e2d", "Repeat emits complete wide clusters.");
        var noWrap = new TerminalBuffer(4, 2); var noWrapFeed = new VtParser(noWrap);
        Write(noWrapFeed, "\u001b[?7labc\u2764\ufe0f");
        Require(noWrap.CursorRow == 0 && noWrap.CursorCol == 3 && noWrap.LineAt(0)[3].Text == "\u2764\ufe0f", "Disabled wrapping preserves an edge emoji cluster safely.");
        Console.WriteLine("PASS: UTF-8 parser preserves terminal widths for accents, CJK, supplementary and emoji clusters.");

        // Thai tone marks take no column and Japanese letters take two, so the KillerSpeed table counts columns.
        foreach (string label in new[] { "Latency", "\u0e40\u0e27\u0e25\u0e32\u0e41\u0e1d\u0e07\u0e02\u0e13\u0e30\u0e27\u0e48\u0e32\u0e07", "\u7121\u8ca0\u8377\u6642\u306e\u9045\u5ef6" })
        {
            var speed = new TerminalBuffer(100, 30); var speedFeed = new VtParser(speed);
            var table = new SpeedTestPresentation(key => key == "Str_Speed_Idle" ? label : "Plain", () => 100);
            var result = new KillerScan.Engine.SpeedTest.SpeedTestResult();
            foreach (string phase in new[] { "Download", "Upload" })
                result.GetType().GetProperty(phase)!.SetValue(result, new KillerScan.Engine.SpeedTest.SpeedTestPhaseResult());
            Write(speedFeed, table.Result(result));
            var ends = Enumerable.Range(0, 30).Select(r => Array.FindLastIndex(speed.LineAt(r), c => c.Ch == '|')).Where(c => c >= 0).ToArray();
            Require(ends.Length >= 6 && ends.All(c => c == 63), "The KillerSpeed table ends in one column for " + label + ": " + string.Join(",", ends));
        }
        Console.WriteLine("PASS: the KillerSpeed table lines up in Thai and Japanese.");

        // Colon sub-parameters from bat, delta or neovim are consumed whole instead of leaking text.
        var colon = new TerminalBuffer(16, 2); var colonFeed = new VtParser(colon);
        Write(colonFeed, "\u001b[38:2::255:0:0mA\u001b[4:3mB\u001b[0mC");
        Require(colon.CursorCol == 3 && colon.LineAt(0)[0].Ch == 'A' && colon.LineAt(0)[1].Ch == 'B' && colon.LineAt(0)[2].Ch == 'C',
            "Colon SGR sequences print nothing of their own: col " + colon.CursorCol);
        Console.WriteLine("PASS: colon sub-parameter sequences are consumed without printing their tails.");

        // After narrowing, a row keeps its wider cells for horizontal scroll; erasing must reach them.
        var narrowed = new TerminalBuffer(8, 2); var narrowedFeed = new VtParser(narrowed);
        Write(narrowedFeed, "ABCDEFGH");
        narrowed.Resize(4, 2);
        Write(narrowedFeed, "\u001b[H\u001b[K");
        var row = narrowed.LineAt(narrowed.ScrollbackCount);
        Require(row.Length == 8 && row.All(cell => cell.Ch == 0), "Erase in line clears the cells beyond a narrowed pane.");
        var cleared = new TerminalBuffer(8, 2); var clearedFeed = new VtParser(cleared);
        Write(clearedFeed, "ABCDEFGH");
        cleared.Resize(4, 2);
        Write(clearedFeed, "\u001b[2J");
        Require(Enumerable.Range(cleared.ScrollbackCount, 2).All(r => cleared.LineAt(r).All(cell => cell.Ch == 0)),
            "Clearing the screen leaves no stale text beyond the visible width.");
        Console.WriteLine("PASS: erasing after a narrowing resize clears hidden columns too.");

        // A batch trim at the scrollback limit must not drag a scrolled-back view toward live or past the end.
        var history = new TerminalBuffer(8, 2) { ScrollbackLimit = 50 }; var historyFeed = new VtParser(history);
        int n = 0;
        while (history.ScrollbackCount < 562) Write(historyFeed, "L" + n++ + "\r\n");
        int scroll = 5;
        string anchor = Text(history.LineAt(history.ScrollbackCount - scroll));
        int countBefore = history.ScrollbackCount; long trimmedBefore = history.TrimmedLines;
        for (int i = 0; i < 3; i++) Write(historyFeed, "L" + n++ + "\r\n");
        Require(history.TrimmedLines > trimmedBefore, "The test pushes the buffer through a batch trim.");
        scroll = TerminalControl.Rebase(scroll, countBefore, trimmedBefore, history);
        Require(scroll > 0 && scroll <= history.ScrollbackCount && Text(history.LineAt(history.ScrollbackCount - scroll)) == anchor,
            "The scrolled-back view keeps showing " + anchor + " after a trim, scroll " + scroll + " of " + history.ScrollbackCount);
        // When the line the view sat on is trimmed away, the view stops at the top of what is left.
        countBefore = history.ScrollbackCount; trimmedBefore = history.TrimmedLines; scroll = 40;
        for (int i = 0; i < 600; i++) Write(historyFeed, "L" + n++ + "\r\n");
        scroll = TerminalControl.Rebase(scroll, countBefore, trimmedBefore, history);
        Require(scroll == history.ScrollbackCount, "A view whose line was trimmed rests at the oldest line: " + scroll + " of " + history.ScrollbackCount);
        Require(TerminalControl.Rebase(0, countBefore, trimmedBefore, history) == 0, "A live view stays live.");
        Require(TerminalControl.ShiftLine(600, 513) == 87 && TerminalControl.ShiftLine(10, 513) == 0, "A selection moves with its trimmed text.");
        Console.WriteLine("PASS: a scrolled-back view and selection hold their line through a scrollback trim.");
    }
    private static string Text(Cell[] line) => new string(line.Where(c => c.Ch > 0).Select(c => (char)c.Ch).ToArray());
    private static void Write(VtParser parser, string text)
    { byte[] bytes = Encoding.UTF8.GetBytes(text); parser.Feed(bytes, bytes.Length); }
    private static void Require(bool value, string message)
    { if (!value) throw new InvalidOperationException(message); }
}
