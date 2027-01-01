using System;
using System.Collections.Generic;
using System.Windows;

// ============================================================
// TABS IN THE TITLE BAR
//
// The sizes and the fit every app's title bar tabs share. Where the strip goes, what it must stay
// clear of and how it is drawn stay in each app.
//
// Rules:
//   - A tab is 2px shorter than the title bar, so it stands clear of the bar's top: 32px in the
//     family's 34px bar (TitleBarSize). Its foot still tucks into the page below (TabTuck).
//     What is in it stands on the line of the app's name: 3px more under it than over it.
//   - A tab is 165px at most. It shrinks to 120px as the title bar fills up, and to 100px once it
//     is crowded. A longer name fades out and scrolls under the pointer (TabTitleScroll).
//   - KillerBench's tabs are named after tools, and several can be too long for that. It passes Fit
//     the width each open name needs. Room that is left once every tab shows then goes to the names
//     that need it, up to 240px a tab and most of it to the longest. Where that isn't enough, the tabs
//     with short names give them what they don't need themselves, down to 120px, but not in 98SE. A
//     tab never leaves the bar for that: as many show as with short names.
//   - A search box or the like beside the tabs gives up its room between those two steps: first the
//     tabs go to 120px, then the box gets narrower, then the tabs go to 100px. Room tells the app
//     how much the tabs ask for. The box is the app's own, and so is how far it shrinks or folds.
//     Work its width out from the window's width and the tabs, never from the width it has now, or
//     the two keep pushing each other at a boundary.
//   - One tab hides the strip and the second brings it back. An app whose tabs are fixed views
//     passes fixedViews and always shows them.
//   - No title bar is kept empty to drag the window by. The app's icon and name are always there for
//     that, so the strip may begin right after the title's last control, with the same small gap as
//     before the caption buttons.
//   - In a long space the tabs have their full size. In a medium one they shrink a little together and
//     fill the bar. In a short one a strip without an overflow menu moves to a row of its own.
//   - When the tabs don't all fit, the strip stays in the title bar, shows as many as do and lists
//     the rest in its overflow menu. The open tab always shows; the app's strip sees to that.
//   - It drops into a row of its own only when not even one tab fits beside its buttons, and comes
//     back up once the window is wide enough again. A strip without an overflow menu drops as soon
//     as its tabs don't all fit.
//   - Each app has a switch that keeps the tabs in their own row, "Tabs in title bar" on the window
//     card, on at first and remembered.
//   - 98SE arranges its title bar and tabs the way the app's other themes do: the same things in the
//     bar, the tabs up or in their own row by the same rules. Its gray tabs keep their own look.
//     Its caption is short, so there it grows to the tabs instead of the tabs to the bar
//     (ClassicBar), or to whatever else rides in it when that is taller, and the tabs then take that
//     height. The open tab stands 2px under the caption's top and runs on over the page's two edge
//     lines, so it joins the page without one. The closed ones stand 2px lower behind it and end
//     where the page begins (ClassicTab). The open one is 2px wider than its place on each side
//     (ClassicOverhang), which the app passes to Fit as before. With nothing but the title in it the
//     caption has the theme's own height again, and WindowChrome's CaptionHeight follows.
//   - The title bar grows with the app size as one piece, in every theme: its height, the icon, the
//     title, the tabs, a search or address box and every button in it, all by BarScale, so nothing in
//     it has another size than its neighbors or the page. TitleBarSize.Grow does all of it in one call,
//     and in 98SE it makes the buttons fill the bar too. They draw their edges and marks on whole
//     pixels themselves (RetroCaptionFace.cs). A theme change has to call it again.
//
// ---- Wiring it up -------------------------------------------------------------------------
//   1. Copy this file unchanged. The namespace is shared on purpose, like TabTuck, and all it asks
//      WPF for is the theme's resources, so the Linux apps compile the same file.
//   2. Work out the stretch the strip may use, in the title bar's own units: from Grab past the
//      title's last control to Gap before the caption buttons, inside the page's rounded corners.
//   3. Pass it to Fit. False means the strip's own row. A strip drawn at the app size passes the
//      stretch divided by its scale and multiplies Left and Width back.
//   4. Set the strip's height from Height, not from the tabs' padding, which leaves them short.
//
// ---- What the apps still have to change ------------------------------------------------------
//   - KillerScan: its TitleTabMax is 150 and its fit is its own. Its five views are fixed, so it
//     passes fixedViews, and 0 for overflow. Its tab height is already right.
//   - KillerShot: its TitleTabMax is 150, it goes up only with room for three tabs, the strip shows
//     from its own TabsShown, and the band keeps its row's height in the title bar.
//   - KillerShell: its strips go up only in a maximized window, by lifting the panes, and each takes
//     its pane's width. Height and Shows apply. Fit does not: it lays out one right-aligned strip.
// ============================================================
namespace KillerFamily.Windowing
{
    /// <summary>A strip that fits the title bar: its left edge and width, one tab's width, and how many tabs show.</summary>
    public struct TitleTabStrip
    {
        public double Left, Width, TabWidth;
        public int Shown;
    }

    /// <summary>
    /// One tab of a row that leans after its page (TitleTabs.Lean). Both edges run from the foot up: X is where the row's own numbers are,
    /// Y is 1 at the foot and 0 at the top. An edge is the same one as its neighbor's. The open tab's have three corners and the others' two.
    /// </summary>
    public sealed class LeaningTab
    {
        /// <summary>The tab's place in the row, for the app to lay it out in. Its edges reach past it.</summary>
        public double Left, Width;
        /// <summary>The room for its icon and name, clear of both edges.</summary>
        public double NameFrom, NameTo;
        /// <summary>The middle of the tab where the name is, a little over the middle of its height.</summary>
        internal double Middle;
        /// <summary>Where the middle of an icon and name of this width goes: the tab's middle, or as near to it as both edges allow.</summary>
        public double Center(double name) => name >= NameTo - NameFrom ? (NameFrom + NameTo) / 2 : Math.Max(NameFrom + name / 2, Math.Min(NameTo - name / 2, Middle));
        public IReadOnlyList<(double X, double Y)> Start = Array.Empty<(double, double)>(), End = Array.Empty<(double, double)>();
        public bool Open;
        /// <summary>From 0, upright, to 1, with the whole trim and step. What the app itself changes for the lean goes by it, so nothing jumps.</summary>
        public double Amount;
    }

    public static class TitleTabs
    {
        /// <summary>The widest a tab gets, the narrowest while anything else in the title bar can still give up room, and
        /// the narrowest of all.</summary>
        public const double Widest = 165, Narrowest = 120, Crowded = 100;
        /// <summary>The widest a tab gets for the sake of its name, in an app that passes the names' widths to Fit.</summary>
        public const double Named = 240;
        /// <summary>The space between the strip and the caption buttons.</summary>
        public const double Gap = 8;
        /// <summary>The space between the title's last control and the strip. None is kept to drag the window by: its icon and
        /// name do that.</summary>
        public const double Grab = Gap;
        /// <summary>How far a tab stands below the top of the title bar.</summary>
        public const double Clear = 2;

        /// <summary>How tall a tab is in a title bar of this height.</summary>
        public static double Height(double titleBar) => Math.Max(0, titleBar - Clear);

        /// <summary>The size of the title bar and everything in it at this app size: the icon, the name, the tabs and the
        /// buttons.</summary>
        /// <param name="classic">98SE. It has the same answer at the moment, and every bar says which one it is.</param>
        public static double BarScale(double appSize, bool classic) => appSize > 0 ? appSize : 1;

        /// <summary>98SE: how far the open tab runs over the page, how much lower a closed one stands, and how much wider
        /// than its place the open one is on each side.</summary>
        public const double ClassicFoot = 2, ClassicStep = 2, ClassicOverhang = 2;

        /// <summary>98SE: how tall the caption is around tabs this tall, their feet included.</summary>
        public static double ClassicBar(double tab) => Clear + Math.Max(0, tab - ClassicFoot);

        /// <summary>98SE: where a tab this tall starts and ends, down from the top of its caption.</summary>
        public static (double Top, double Bottom) ClassicTab(double tab, bool open) =>
            open ? (Clear, ClassicBar(tab) + ClassicFoot) : (Clear + ClassicStep, ClassicBar(tab));

        /// <summary>98SE: the size of the window's buttons, and of the others beside them, in a caption this tall. They fill it,
        /// with Clear over and under them, and are 2 wider than tall: 20 by 18 in a caption of 22, as the theme has them.
        /// Everything comes out in whole pixels, with as many over a button as under it.</summary>
        /// <param name="pixels">Pixels for one unit of the bar, the display's scale and the app size together.</param>
        public static (double Width, double Height) ClassicButton(double bar, double pixels)
        {
            double edge = Math.Floor(Clear * pixels + 0.5), tall = Math.Max(edge, Math.Floor(bar * pixels + 0.5) - 2 * edge);
            return ((tall + edge) / pixels, tall / pixels);
        }

        /// <summary>Whether the strip shows at all with this many tabs.</summary>
        public static bool Shows(int tabs, bool fixedViews = false) => tabs > (fixedViews ? 0 : 1);

        /// <summary>The stretch that holds every tab at Narrowest, before they get crowded. See Fit for the rest.</summary>
        public static double Room(int tabs, double before, double button) =>
            Math.Max(1, tabs) * Narrowest + Math.Max(0, before) + Math.Max(0, button);

        /// <summary>
        /// Fits the strip between two points of the title bar, right-aligned on the second. False when it has to go in
        /// its own row.
        /// </summary>
        /// <param name="before">Room the strip needs at the ends of its tabs: a foot curve left of the first one and
        /// another right of the last, or the open tab loses a foot there.</param>
        /// <param name="button">Width of the new tab button, 0 without one.</param>
        /// <param name="overflow">Width of the overflow button, which takes its room only when not every tab fits. 0 for
        /// a strip without an overflow menu, where either all tabs fit or the strip goes in its own row.</param>
        public static bool Fit(double from, double to, int tabs, double before, double button, double overflow, out TitleTabStrip strip)
        {
            strip = default;
            int open = Math.Max(1, tabs);
            double forAll = to - from - Math.Max(0, before) - Math.Max(0, button), forSome = forAll - overflow;
            bool all = open * Crowded <= forAll;
            if (!all && !(overflow > 0 && Crowded <= forSome)) return false;

            double room = all ? forAll : forSome;
            strip.Shown = all ? open : (int)(room / Crowded);
            strip.TabWidth = Math.Min(Widest, room / strip.Shown);
            strip.Width = strip.TabWidth * strip.Shown + to - from - room;
            strip.Left = to - strip.Width;
            return true;
        }

        // A Windows contrast theme has no cut paper either, but icons of one color.
        private static bool Classic => Application.Current is { } app && app.TryFindResource("CutPaper") is false && app.TryFindResource("OneColorIcons") is not true;

        /// <summary>
        /// The same fit for an app whose names have to stay readable. When every tab shows, the room left in the stretch goes
        /// to the tabs whose names need more than they have, in proportion to what each lacks. What is lacking then comes from
        /// the tabs that are wider than their names need, and none of those goes under Narrowest. The strip's Width and Left
        /// include it.
        /// </summary>
        /// <param name="names">The width each open tab needs to show its whole name.</param>
        /// <param name="widths">Each tab's own width, in the same order.</param>
        public static bool Fit(double from, double to, IReadOnlyList<double> names, double before, double button, double overflow, out TitleTabStrip strip, out double[] widths) =>
            Fit(from, to, names, before, button, overflow, Classic, out strip, out widths);

        /// <summary>The same, for a strip that says itself whether it is 98SE's.</summary>
        /// <param name="classic">98SE, where no tab gives up any of its own width.</param>
        public static bool Fit(double from, double to, IReadOnlyList<double> names, double before, double button, double overflow, bool classic, out TitleTabStrip strip, out double[] widths)
        {
            widths = new double[names.Count];
            if (!Fit(from, to, names.Count, before, button, overflow, out strip)) return false;
            double lacking = 0;
            foreach (double name in names) lacking += Lacks(name, strip.TabWidth);
            double left = strip.Shown < names.Count ? 0 : Math.Min(lacking, Math.Max(0, to - from - strip.Width));
            for (int tab = 0; tab < widths.Length; tab++) widths[tab] = strip.TabWidth + (lacking > 0 ? left * Lacks(names[tab], strip.TabWidth) / lacking : 0);
            strip.Width += left;
            strip.Left -= left;
            double spare = 0;
            for (int tab = 0; tab < widths.Length; tab++) spare += Spare(names[tab], strip.TabWidth);
            double given = classic || strip.Shown < names.Count ? 0 : Math.Min(lacking - left, spare);
            if (given > 0)
                for (int tab = 0; tab < widths.Length; tab++)
                    widths[tab] += given * (Lacks(names[tab], strip.TabWidth) / lacking - Spare(names[tab], strip.TabWidth) / spare);
            return true;

            static double Lacks(double name, double has) => Math.Max(0, Math.Min(Named, name) - has);
            static double Spare(double name, double has) => Math.Max(0, has - Math.Max(Narrowest, name));
        }

        // ---- leaning tabs ----
        //
        // A side panel pushes the page over, and the open tab has to stand on its page. So the feet of the tabs travel with the page's edge,
        // and their tops go along only part of the way. The row's other end stays. Every line is a little askew, as if cut by hand, and always
        // the same one in the same place. Sizes are in units of a tab 34 high, at 100%.

        /// <summary>How far the tops go, of what the feet do.</summary>
        public const double LeanTops = 0.75;
        /// <summary>The corner that is trimmed off the open tab's slanted side: so far under the top, and so far along.</summary>
        public const double LeanTrim = 14, LeanTrimAlong = 5.5;
        /// <summary>The open tab's other side: almost straight down to the bend, so far along, and then a step outward at the foot.</summary>
        public const double LeanBend = 24, LeanRun = 5.5, LeanStep = 9.5;
        /// <summary>How far the line between two closed tabs leans.</summary>
        public const double LeanDivider = 4;
        /// <summary>The slant at which the row is through with changing from upright, and the widest there is: past it the tops go as far as the feet.</summary>
        public const double LeanWhole = 30, LeanMost = 45;
        /// <summary>An open tab that leans less than this has no trim, and one that leans less than that no step. From there on they grow from nothing,
        /// and are whole when it leans so much more.</summary>
        public const double LeanTrimFrom = 20, LeanStepFrom = 26, LeanGrown = 6;
        /// <summary>The narrowest foot of an open tab.</summary>
        public const double LeanFoot = 48;
        /// <summary>What stays free between an edge and the icon and name. In the open tab the marker stroke reaches past them.</summary>
        public const double LeanClear = 4, LeanStroke = 12;
        private const double LeanTall = 34, NamesTop = 7, NamesFoot = 27, NamesMiddle = 19;

        // How the open tab in each place is cut differently from the sizes above, counted from the panel's end and from the start again after the
        // last. The first is the one the sizes were drawn for. How crooked the top is comes from the upright tab's own cuts.
        // Corner is a small trim at the top of the other side, so far down and so far along. A place that has it has no step.
        private static readonly (double Slant, double Trim, double TrimAlong, double Run, double Bend, double Step, double Foot, double Corner, double CornerAlong)[] Cuts =
        {
            (0, 1, 0.8, 0.9, -0.7, -0.9, -0.5, 0, 0), (2.8, -2.5, 2.5, -3, 4, 1.5, 1, 4.2, 4.8), (-2.8, 3, -2, 3, -4, -2, -1, 0, 0), (2, -2, 1.5, -5, 3, 2, 1.5, 0, 0),
            (-2, 4, -1.5, 1.5, -2, -1, 0, 0, 0), (1.2, 2, 2, -2, 2, 1, -1, 0, 0), (-1.2, -3, -1, 2.5, -3, -1.5, 0.5, 0, 0),
        };
        // And how much more or less the line before each closed tab leans.
        private static readonly double[] Dividers = { 1, -1.6, 1.8, 0.2, -0.9, 2.4, -2.2 };

        /// <summary>The part of the row over the page, for tabs that don't lean, as in 98SE: they share this stretch and begin where the page does.</summary>
        public static (double From, double To) OverPage(double from, double to, double pageFrom, double pageTo) =>
            !(pageTo > pageFrom) ? (from, to) : (Math.Min(to, Math.Max(from, pageFrom)), Math.Max(from, Math.Min(to, pageTo)));

        /// <summary>
        /// The row while a side panel has pushed its page in from one end. from and to are where the row is with the panel shut, and names is
        /// the width each tab's icon and name take. Nothing comes back while the page reaches past the row, and then the tabs are as ever.
        /// fits is false when a name has no room, whichever tab is open, so stepping through the tabs never moves the row.
        /// </summary>
        public static LeaningTab[] Lean(double from, double to, double pageFrom, double pageTo, int open, IReadOnlyList<double> names, out bool fits)
        {
            fits = true;
            var (left, right) = OverPage(from, to, pageFrom, pageTo);
            if (names.Count == 0 || !(pageTo > pageFrom) || !(right > left)) return Array.Empty<LeaningTab>();
            if (left > from) return Row(from, to, left, open, names, out fits);
            if (right >= to) return Array.Empty<LeaningTab>();
            // The panel is at the other end: the same in a mirror.
            var turned = new double[names.Count];
            for (int i = 0; i < turned.Length; i++) turned[i] = names[turned.Length - 1 - i];
            LeaningTab[] row = Row(-to, -from, -right, names.Count - 1 - open, turned, out fits);
            Array.Reverse(row);
            foreach (LeaningTab tab in row) Turn(tab);
            return row;
        }

        private static void Turn(LeaningTab tab)
        {
            (tab.Start, tab.End) = (Mirror(tab.End), Mirror(tab.Start));
            (tab.NameFrom, tab.NameTo) = (-tab.NameTo, -tab.NameFrom);
            tab.Left = -tab.Left - tab.Width;
            tab.Middle = -tab.Middle;
        }

        /// <summary>
        /// The same for a row that scrolls and whose tabs keep their widths: each one leans by where it is at the moment. Ask again on every step
        /// of the scrolling. A tab that isn't over the panel comes back as null and is upright, in its own place. One that is all the way
        /// before the page has a width of 0, and the app hides it. NameFrom and NameTo never cross, but can be too close for anything.
        /// </summary>
        /// <param name="start">Where the first tab begins now, scrolled as it is. That can be far before the row.</param>
        /// <param name="widths">Each tab's own width.</param>
        /// <param name="pageFrom">Where the page begins, or negative infinity without a panel there.</param>
        /// <param name="pageTo">Where the page ends, or infinity without a panel there. What a scrolled row has past its end doesn't lean.</param>
        public static LeaningTab?[] LeanInPlace(double start, IReadOnlyList<double> widths, double pageFrom, double pageTo, int open)
        {
            int count = widths.Count;
            var row = new LeaningTab?[count];
            if (!(pageTo > pageFrom)) return row;
            double end = start;
            for (int i = 0; i < count; i++) end += widths[i];
            bool turned = !(start < pageFrom);
            if (turned && !(end > pageTo)) return row;
            double at = turned ? -end : start, page = turned ? -pageTo : pageFrom;
            for (int place = 0; place < count && at < page; place++)
            {
                int i = turned ? count - 1 - place : place;
                double next = at + widths[i];
                LeaningTab tab = row[i] = OverPanel(at, next, page, place, i == open);
                if (turned) Turn(tab);
                at = next;
            }
            return row;
        }

        // Its foot is at the page's edge and its top where the lean has it. The side it shares with the next tab is upright, as that one is, until
        // it gets to the page's edge itself. The last of a tab is so narrow that its slant goes with it, or the next one would begin with a jump.
        private static LeaningTab OverPanel(double at, double next, double page, int place, bool open)
        {
            double foot = Math.Min(page, next), room = Math.Max(0, next - page), slant = Math.Min(Math.Min((1 - LeanTops) * (page - at), LeanMost), room / 2);
            double amount = Math.Min(1, slant / LeanWhole);
            if (!(room > 0)) { foot = next = page; }
            var cut = Cuts[place % Cuts.Length];
            double wider = open ? slant + cut.Slant * amount : slant, part = open ? Part(slant, LeanTrimFrom) : 0;
            double trim = Mix(1, LeanTrim + cut.Trim, part) / LeanTall, x = foot - wider * (1 - trim);
            var begin = open ? new[] { (foot, 1.0), (x, trim), (Mix(foot - wider, x + LeanTrimAlong + cut.TrimAlong, part), 0.0) } : new[] { (foot, 1.0), (foot - wider, 0.0) };
            var end = open ? new[] { (next, 1.0), (next, 0.5), (next, 0.0) } : new[] { (next, 1.0), (next, 0.0) };
            double clear = open ? LeanStroke : LeanClear, from = Farthest(begin, 1) + clear, to = next - clear;
            if (to < from || !(room > 0)) from = to = room > 0 ? (from + to) / 2 : page;
            return new LeaningTab
            {
                Left = foot - slant / 2, Width = next - foot + slant / 2, Start = begin, End = end, Open = open, Amount = amount,
                NameFrom = from, NameTo = to, Middle = (Farthest(begin, 1, NamesMiddle) + next) / 2,
            };
        }

        private static (double X, double Y)[] Mirror(IReadOnlyList<(double X, double Y)> edge)
        {
            var other = new (double X, double Y)[edge.Count];
            for (int i = 0; i < other.Length; i++) other[i] = (-edge[i].X, edge[i].Y);
            return other;
        }

        private static LeaningTab[] Row(double from, double to, double foot, int open, IReadOnlyList<double> names, out bool fits)
        {
            int count = names.Count;
            double slant = Math.Min((1 - LeanTops) * (foot - from), LeanMost);
            slant = Math.Max(0, Math.Min(slant, 2 * ((to - foot) / count - LeanFoot)));
            double amount = Math.Min(1, slant / LeanWhole);
            // Halfway up the row begins here. What an edge takes from a tab is the same however wide the tab is.
            double begin = foot - slant / 2, share = (to - begin) / count;
            fits = true;
            double[] wide = Array.Empty<double>();
            for (int one = 0; one < count; one++)
            {
                var even = new double[count];
                for (int i = 0; i < count; i++) even[i] = share;
                LeaningTab[] row = Cut(begin, to, slant, amount, one, even);
                double asked = 0;
                var needs = new double[count];
                for (int i = 0; i < count; i++) asked += needs[i] = names[i] + share - (row[i].NameTo - row[i].NameFrom);
                if (asked > to - begin + 0.001) fits = false;
                if (one == open) wide = Shares(needs, to - begin);
            }
            return wide.Length == 0 ? Array.Empty<LeaningTab>() : Cut(begin, to, slant, amount, open, wide);
        }

        // All the same, and where a name needs more, the others share what is left.
        private static double[] Shares(double[] needs, double room)
        {
            var wide = new double[needs.Length];
            double left = room;
            int others = needs.Length;
            for (bool more = true; more && others > 0;)
            {
                more = false;
                double each = left / others;
                for (int i = 0; i < wide.Length; i++)
                    if (wide[i] == 0 && needs[i] > each) { left -= wide[i] = needs[i]; others--; more = true; break; }
            }
            for (int i = 0; i < wide.Length; i++) if (wide[i] == 0) wide[i] = Math.Max(0, left / Math.Max(1, others));
            return wide;
        }

        private static double Part(double slant, double from) => Math.Max(0, Math.Min(1, (slant - from) / LeanGrown));
        private static double Mix(double none, double all, double part) => none + (all - none) * part;

        private static LeaningTab[] Cut(double begin, double to, double slant, double amount, int open, double[] wide)
        {
            int count = wide.Length;
            var edges = new (double X, double Y)[count + 1][];
            double at = begin;
            for (int i = 0; i <= count; i++)
            {
                if (i == count) at = to;
                if (i == open)
                {
                    var cut = Cuts[i % Cuts.Length];
                    // The row's other end stays, so the further along, the less it leans.
                    double own = slant * (count - i) / count, wider = own + cut.Slant * amount, part = Part(own, LeanTrimFrom);
                    double foot = at + own / 2, trim = Mix(1, LeanTrim + cut.Trim, part) / LeanTall, x = foot - wider * (1 - trim);
                    edges[i] = new[] { (foot, 1.0), (x, trim), (Mix(foot - wider, x + LeanTrimAlong + cut.TrimAlong, part), 0.0) };
                }
                else if (i == open + 1)
                {
                    var cut = Cuts[open % Cuts.Length];
                    double own = slant * (count - open) / count, part = Part(own, LeanStepFrom), over = i == count ? to : double.NaN;
                    double run = (LeanRun + cut.Run) * amount;
                    if (cut.Corner > 0)
                    {
                        double low = double.IsNaN(over) ? at + run / 2 : over, small = Part(own, LeanTrimFrom), down = Mix(1, cut.Corner, small) / LeanTall;
                        edges[i] = new[] { (low, 1.0), (low - run * (1 - down), down), (low - run - cut.CornerAlong * small, 0.0) };
                        at += i < count ? wide[i] : 0;
                        continue;
                    }
                    double step = LeanStep + cut.Step, bend = (LeanBend + cut.Bend) / LeanTall;
                    // From one straight line to the two with the step.
                    double foot = at + Mix(run / 2, LeanRun / 3 + LeanStep + cut.Foot, part), top = at + Mix(-run / 2, LeanRun / 3 + LeanStep + cut.Foot - step - run, part);
                    double bent = Mix(foot + (top - foot) * (1 - bend), foot - step, part), by = double.IsNaN(over) ? 0 : over - foot;
                    edges[i] = new[] { (foot + by, 1.0), (bent + by, bend), (top + by, 0.0) };
                }
                else
                {
                    double lean = i == count ? 0 : (LeanDivider + Dividers[i % Dividers.Length]) * amount;
                    edges[i] = new[] { (at + lean / 2, 1.0), (at - lean / 2, 0.0) };
                }
                if (i < count) at += wide[i];
            }
            var row = new LeaningTab[count];
            at = begin;
            for (int i = 0; i < count; i++)
            {
                double clear = i == open ? LeanStroke : LeanClear;
                row[i] = new LeaningTab
                {
                    Left = at, Width = wide[i], Start = edges[i], End = edges[i + 1], Open = i == open, Amount = amount,
                    NameFrom = Farthest(edges[i], 1) + clear, NameTo = Farthest(edges[i + 1], -1) - clear,
                    Middle = (Farthest(edges[i], 1, NamesMiddle) + Farthest(edges[i + 1], -1, NamesMiddle)) / 2,
                };
                at += wide[i];
            }
            return row;
        }

        // The edge's farthest point to the right (1) or the left (-1) between the top and the foot of icon and name.
        private static double Farthest((double X, double Y)[] edge, int way, double foot = NamesFoot)
        {
            double most = double.NegativeInfinity;
            void Take(double x) => most = Math.Max(most, way * x);
            foreach (double y in new[] { NamesTop / LeanTall, foot / LeanTall }) Take(Along(edge, y));
            foreach (var (x, y) in edge) if (y > NamesTop / LeanTall && y < foot / LeanTall) Take(x);
            return way * most;
        }

        /// <summary>Where an edge is at this height, 1 at the foot and 0 at the top.</summary>
        public static double Along(IReadOnlyList<(double X, double Y)> edge, double y)
        {
            for (int i = 1; i < edge.Count; i++)
            {
                var (low, high) = (edge[i - 1], edge[i]);
                if (y >= high.Y || i == edge.Count - 1) return low.Y <= high.Y ? high.X : low.X + (high.X - low.X) * (low.Y - y) / (low.Y - high.Y);
            }
            return edge.Count > 0 ? edge[0].X : double.NaN;
        }
    }
}
