#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using KillerFamily.Theming;
using KillerScan.Services;

namespace KillerScan.Controls
{
    /// <summary>
    /// The keys of a keyboard map and of a shortcut list, cut from paper. Every map is built from these, the kit's own
    /// (Shell/ShortcutsOverlay.cs) and those an app has itself:
    /// <list type="bullet">
    /// <item><see cref="Key"/> is a key on the map. One with a shortcut stands up from the card and has what it does on a marker
    /// stroke in its group's color. One without is faded and has the film grain.</item>
    /// <item><see cref="Stroke"/> is a group's name on that same stroke, for the color key above the map and the headings of the list.</item>
    /// <item><see cref="Keys"/> is a shortcut in the list, each of its keys a small piece of its own.</item>
    /// </list>
    /// They have the colors of the theme that is on while they are made, so a map is built again when the theme changes. In 98SE and in a
    /// Windows contrast theme nothing is cut (<see cref="Cut"/> is false) and a map draws its plain keys instead.
    /// </summary>
    public sealed class PaperKey : Border
    {
        /// <summary>A key one unit wide with the gap beside it, the gap, and how high a key is.</summary>
        public const double Unit = 60, Gap = 4, High = 58;

        /// <summary>The size of the words on a key's stroke, and the smallest they get so that they fit. Words that are too long for
        /// that are left out, and the stroke stays empty.</summary>
        public const double Words = 10, Smallest = 9;

        // How far a stroke reaches past the key on either side, and the room beside the words on it.
        private const double Past = 3, Beside = 3;

        /// <summary>Whether the theme cuts its pieces from paper now.</summary>
        public static bool Cut(FrameworkElement at) => at.TryFindResource("CutPaper") is true;

        private readonly string _spoken;

        /// <summary>The size of the words on its stroke, or 0 when they are too long for the key and were left out.</summary>
        internal double WordSize { get; private set; }

        private PaperKey(string spoken) => _spoken = spoken;

        /// <summary>
        /// One key of the map, <paramref name="units"/> wide.
        /// </summary>
        /// <param name="at">An element in the window, which knows the theme.</param>
        /// <param name="name">What is printed on the key.</param>
        /// <param name="place">Its number on the board. It says how the key is cut.</param>
        /// <param name="action">What it does, in as few words as there are. Null for a key without a shortcut.</param>
        /// <param name="ink">The name of its group's color in the theme, such as KsCatFile.</param>
        /// <param name="held">A Ctrl, Shift or Alt key that is held for the keys that are shown now.</param>
        /// <param name="spoken">What a screen reader says: the keys, all of what they do, and the group.</param>
        public static PaperKey Key(FrameworkElement at, string name, double units, int place, string? action = null, string? ink = null, bool held = false, string? spoken = null)
        {
            bool lit = action is not null && ink is not null;
            double wide = Unit * units - Gap;
            var face = new CutFace { AtOnce = true, Lifted = lit || held, IsEnabled = lit || held, Opacity = lit || held ? 1 : 0.4 };
            CutTab.SetPlace(face, place);
            var cap = Text(at, name, 12.5);
            cap.HorizontalAlignment = HorizontalAlignment.Center;
            cap.VerticalAlignment = lit ? VerticalAlignment.Top : VerticalAlignment.Center;
            cap.Margin = new Thickness(0, lit ? 5 : 0, 0, 0);
            if (held)
            {
                face.SetResourceReference(BackgroundProperty, "SelectionBg");
                cap.SetResourceReference(TextBlock.ForegroundProperty, "SelectionFg");
            }
            else
            {
                face.Background = Face(at);
                cap.SetResourceReference(TextBlock.ForegroundProperty, lit ? "TextBrush" : "MutedTextBrush");
            }
            var all = new Grid { Children = { face, cap } };
            var key = new PaperKey(spoken ?? name) { Width = wide, Height = High, Margin = new Thickness(0, 0, Gap, 0), Child = all };
            if (!lit) return key;

            var words = Text(at, action!, Words);
            words.TextAlignment = TextAlignment.Center;
            words.TextWrapping = TextWrapping.Wrap;
            words.FlowDirection = at.FlowDirection;
            words.HorizontalAlignment = HorizontalAlignment.Center;
            // At a screen scale such as 125% the margins go to whole pixels and can take almost one unit from the words.
            key.WordSize = Fit(at, words, wide - 2 * Beside - 1, High - 27);
            if (key.WordSize == 0) (words.Text, words.FontSize) = (" ", Smallest);
            Grid stroke = On(at, words, ink!, new Thickness(Past + Beside, 2, Past + Beside, 3));
            stroke.MinHeight = 20;
            stroke.VerticalAlignment = VerticalAlignment.Bottom;
            stroke.Margin = new Thickness(-Past, 0, -Past, 4);
            all.Children.Add(stroke);
            key.Lift();
            return key;
        }

        // A key that does something goes up under the pointer, by one more pixel than it already stands up.
        private void Lift()
        {
            var up = new TranslateTransform();
            RenderTransform = up;
            void Go(double to, double ms) => up.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(to, Anim.Length(ms)) { EasingFunction = Anim.SlideEase });
            this.MouseEnter += (_, _) => Go(-1, Anim.LiftMs);
            this.MouseLeave += (_, _) => Go(0, Anim.LowerMs);
        }

        /// <summary>A group's name on a stroke in the group's color.</summary>
        public static FrameworkElement Stroke(FrameworkElement at, string words, string ink, double size = 11.5)
        {
            var text = Text(at, words, size);
            text.TextWrapping = TextWrapping.Wrap;
            Grid stroke = On(at, text, ink, new Thickness(11, 3, 12, 4));
            stroke.HorizontalAlignment = HorizontalAlignment.Left;
            return stroke;
        }

        /// <summary>The color key above a map: every group it has, each on its stroke.</summary>
        public static WrapPanel Groups(FrameworkElement at, IEnumerable<(string Words, string Ink)> groups)
        {
            var row = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Left };
            foreach (var (words, ink) in groups)
            {
                var stroke = Stroke(at, words, ink, 11);
                stroke.Margin = new Thickness(0, 0, 10, 4);
                row.Children.Add(stroke);
            }
            return row;
        }

        /// <summary>
        /// A shortcut as it stands in the list, such as "Ctrl+Shift+Plus / Minus": every key is a small piece. It wraps between two
        /// shortcuts and never inside one. A screen reader reads it as it is written.
        /// </summary>
        public static FrameworkElement Keys(FrameworkElement at, string keys, int place)
        {
            var row = new WrapPanel();
            string[] ways = keys.Split(new[] { " / " }, StringSplitOptions.None);
            for (int i = 0; i < ways.Length; i++) row.Children.Add(Way(at, ways[i], ref place, i < ways.Length - 1));
            // The keys read from the left everywhere, like the keyboard, and stand where the row begins, on the right in Arabic.
            return new PaperKey(keys) { Child = row, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        }

        /// <summary>The width that holds each of these shortcuts on a line, and <paramref name="least"/> when all of them need less.</summary>
        public static double KeysWidth(FrameworkElement at, IEnumerable<string> keys, double least)
        {
            int place = 0;
            foreach (string way in keys.SelectMany(one => one.Split(new[] { " / " }, StringSplitOptions.None)).Distinct())
            {
                var one = Way(at, way, ref place, true);
                one.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                least = Math.Max(least, Math.Ceiling(one.DesiredSize.Width));
            }
            return least;
        }

        private static StackPanel Way(FrameworkElement at, string keys, ref int place, bool more)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
            // A plus sign that is a key itself stands at the end.
            string[] names = keys.EndsWith("++", StringComparison.Ordinal) ? keys.Substring(0, keys.Length - 2).Split('+').Append("+").ToArray() : keys.Length == 1 ? new[] { keys } : keys.Split('+');
            foreach (string name in names)
            {
                var text = Text(at, name, 10.5);
                text.HorizontalAlignment = HorizontalAlignment.Center;
                text.VerticalAlignment = VerticalAlignment.Center;
                text.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
                var piece = new CutFace { AtOnce = true, Lifted = true, Background = Face(at), MinWidth = 20, Height = 19, Padding = new Thickness(6, 0, 6, 0), Margin = new Thickness(0, 1, 4, 0), Child = text };
                CutTab.SetPlace(piece, place++);
                row.Children.Add(piece);
            }
            if (more)
            {
                var slash = Text(at, "/", 10.5);
                slash.Margin = new Thickness(0, 0, 4, 0);
                slash.VerticalAlignment = VerticalAlignment.Center;
                slash.SetResourceReference(TextBlock.ForegroundProperty, "MutedTextBrush");
                row.Children.Add(slash);
            }
            return row;
        }

        private static TextBlock Text(FrameworkElement at, string words, double size)
        {
            var text = new TextBlock { Text = words, FontSize = size };
            if (at.TryFindResource("UiFont") is FontFamily font) text.FontFamily = font;
            // Words in whole pixels, as a window shows them, are wider, and these are measured before they are in the window.
            TextOptions.SetTextFormattingMode(text, TextOptions.GetTextFormattingMode(at));
#if NET48 || WINDOWS
            // Whole pixels are another width at another scale, and a text outside a window has the main screen's.
            VisualTreeHelper.SetRootDpi(text, VisualTreeHelper.GetDpi(at));
#endif
            return text;
        }

        // The words on a stroke, which is as large as they are with this much room around them, or as whatever holds it.
        private static Grid On(FrameworkElement at, TextBlock words, string ink, Thickness room)
        {
            Color color = Ink(at, ink);
            words.Margin = room;
            words.VerticalAlignment = VerticalAlignment.Center;
            // A ring leaves them on the card itself.
            if (Marker.ThemeHasPencil(at)) words.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
            else words.Foreground = Solid(Letters(color));
            // In a frame of its own the stroke is as wide as the frame, and not as what comes after it.
            var stroke = new Border { IsHitTestVisible = false, Child = new MarkerBack { Words = words.Text, Ink = Solid(color) } };
            return new Grid { Children = { stroke, words } };
        }

        /// <summary>The words in the largest size that fits: every word on one line, and all the lines in the height there is. 0 when none does.</summary>
        private static double Fit(FrameworkElement at, TextBlock words, double wide, double high)
        {
            // Scripts that are written without spaces, from Thai to Khmer and those of East Asia, break between any two signs or by their
            // own rules. Between the two are Vietnamese letters and the joiners inside Persian words.
            string[] parts = words.Text!.Split(' ', '-').Where(part => part.Length > 0 && part.All(sign => (int)sign is < 0x0E00 or >= 0x1E00 and < 0x2E80)).ToArray();
            for (double size = Words; size >= Smallest; size -= 0.5)
            {
                words.FontSize = size;
                words.Measure(new Size(wide, double.PositiveInfinity));
                if (words.DesiredSize.Height <= high && parts.All(part => Wide(at, part, size) <= wide)) return size;
            }
            return 0;
        }

        private static double Wide(FrameworkElement at, string word, double size)
        {
            var text = Text(at, word, size);
            text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            return text.DesiredSize.Width;
        }

        // ---- colors --------------------------------------------------------------------------------------------------

        // White paper on a light theme, and elsewhere the color of a small button.
        private static Brush Face(FrameworkElement at) =>
            at.TryFindResource("TextBrush") is SolidColorBrush { Color: var text } && ColorContrast.Lightness(text) < 50 ? Brushes.White
                : at.TryFindResource("QuietFaceBrush") as Brush ?? Brushes.Transparent;

        /// <summary>The color of a group's stroke. The theme's own is made for words on the card, and a light theme has it dark, so it is
        /// lit up here until it is a bright color and black words are easy to read on it. That keeps a group in one color in every theme.</summary>
        internal static Color Ink(FrameworkElement at, string key)
        {
            Color start = (at.TryFindResource(key) as SolidColorBrush)?.Color ?? Colors.Gray, color = start;
            double most = Math.Max(start.R, Math.Max(start.G, start.B)), least = Math.Min(start.R, Math.Min(start.G, start.B));
            double middle = (most + least) / 510, spread = most == least ? 0 : (most - least) / 255 / (1 - Math.Abs(2 * middle - 1));
            for (double light = middle; (light < 0.5 || ColorContrast.Contrast(color, Colors.Black) < 7) && light < 1; light += 0.01)
            {
                // The same hue and strength, one step lighter.
                double reach = (1 - Math.Abs(2 * light - 1)) * spread * 255, foot = light * 255 - reach / 2;
                byte At(byte of) => (byte)Math.Round(Math.Max(0, Math.Min(255, foot + (most == least ? 0 : (of - least) / (most - least)) * reach)));
                color = Color.FromRgb(At(start.R), At(start.G), At(start.B));
            }
            return color;
        }

        internal static Color Letters(Color ink) => ColorContrast.Contrast(ink, Colors.Black) >= ColorContrast.Contrast(ink, Colors.White) ? Colors.Black : Colors.White;

        private static SolidColorBrush Solid(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        // ---- screen readers ------------------------------------------------------------------------------------------

        // A plain Border says nothing to a screen reader. This one is read as a whole, and not once more key by key.
#if NET48 || WINDOWS
        protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer() => new Peer(this);

        private sealed class Peer : System.Windows.Automation.Peers.FrameworkElementAutomationPeer
        {
            internal Peer(PaperKey key) : base(key) { }
            protected override string GetNameCore() => AutomationProperties.GetName(Owner) is { Length: > 0 } given ? given : ((PaperKey)Owner)._spoken;
            protected override System.Windows.Automation.Peers.AutomationControlType GetAutomationControlTypeCore() => System.Windows.Automation.Peers.AutomationControlType.Text;
            protected override List<System.Windows.Automation.Peers.AutomationPeer>? GetChildrenCore() => null;
        }
#else
        protected override Avalonia.Automation.Peers.AutomationPeer OnCreateAutomationPeer() => new Peer(this);

        private sealed class Peer : Avalonia.Automation.Peers.ControlAutomationPeer
        {
            internal Peer(PaperKey key) : base(key) { }
            protected override string? GetNameCore() => base.GetNameCore() is { Length: > 0 } given ? given : ((PaperKey)Owner)._spoken;
            protected override Avalonia.Automation.Peers.AutomationControlType GetAutomationControlTypeCore() => Avalonia.Automation.Peers.AutomationControlType.Text;
            protected override IReadOnlyList<Avalonia.Automation.Peers.AutomationPeer>? GetChildrenCore() => null;
        }
#endif
    }
}
