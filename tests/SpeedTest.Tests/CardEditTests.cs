using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Threading;
using KillerFamily.Controls;

// A customizable card is rebuilt on every open. Each build takes the last build's handlers off the card, so
// opening it again and again never piles up handlers or keeps old tile trees alive. While editing, the keyboard
// reaches everything the mouse does: Tab walks the card's tiles, Reset, the drawer's tiles and the X, Enter moves
// a tile and the keyboard follows it to the other side, Reset puts the default back, and the X hands focus to the
// pencil. In the drawer the keyboard is a drawn cursor while focus stays on the card, so the card never closes.
internal static class CardEditTests
{
    private const string EditTip = "Customize this card";
    private const string DoneTip = "Done";
    private const string ResetTip = "Reset to default";

    internal static void Run()
    {
        string? saved = null;
        var edit = new CardEdit(() => saved, value => saved = value) { DefaultHidden = t => t.Id == "spare", EditTip = EditTip, DoneTip = DoneTip, ResetTip = ResetTip };
        var card = CardBuilder.Menu();

        // Twenty more opens leave the card with exactly the handlers one open gave it, and the first build's tree goes.
        var first = BuildAway(card, edit);
        var counts = HandlerCounts(card);
        for (int i = 0; i < 20; i++) Build(card, edit);
        var after = HandlerCounts(card);
        Require(counts.SequenceEqual(after), $"Reopening the card keeps its handler count: {string.Join(",", counts)} then {string.Join(",", after)}.");
        // WPF's layout queue holds every new element until a layout pass runs, so one runs before collecting.
        Pump();
        for (int i = 0; i < 3; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); }
        Require(!first.IsAlive, "A card's earlier build is released once the card is rebuilt.");
        Console.WriteLine("PASS: rebuilding a customizable card never piles up handlers or old tiles.");

        var host = new Border { Width = 640, Height = 420 };
        var window = new Window
        {
            Content = host, Width = 800, Height = 600, Left = -20000, Top = -20000,
            ShowInTaskbar = false, WindowStyle = WindowStyle.None
        };
        // Active, as the app's own window is when its card opens: a popup only takes keyboard focus for an active window.
        window.Show();
        window.Activate();
        try
        {
            var strip = Build(card, edit);
            card.PlacementTarget = host;
            card.Placement = PlacementMode.Bottom;
            card.IsOpen = true;
            Pump();
            Require(card.IsOpen, "The card opens.");

            var pencil = Descendants(strip).OfType<Button>().First(b => AutomationProperties.GetName(b) == EditTip);
            // A popup only takes keyboard focus on the input desktop, so this runs in a signed-in session, never a hidden one.
            Require(pencil.Focus(), "The pencil takes keyboard focus.");
            Press(Key.Enter);
            Require(CardBuilder.IsEditing(card), "Enter on the pencil opens editing.");
            Require(Spot(card) == "Copy" && OnCard(card), $"Editing starts on the card's first tile, not {Spot(card)}.");

            // Enter hides the tile, the keyboard follows it into the drawer, and Enter there brings it back. The card
            // stays open and keeps keyboard focus the whole time: focus in the drawer's own popup would shut the menu.
            Press(Key.Enter);
            Require(saved == "v2:paste|delete|find/copy|spare", $"Enter sends Copy to the drawer: {saved}.");
            Require(Spot(card) == "Copy" && CardBuilder.KeyboardCursor(card) is not null, $"The keyboard follows Copy into the drawer, not {Spot(card)}.");
            Require(Open(card), "The keyboard in the drawer keeps the card open, editing and focused.");
            var tile = Face(CardBuilder.KeyboardCursor(card)!);
            // The tile slides into the drawer (up to 180 ms). Read it once it rests: mid-slide it sits on a fraction of a
            // pixel, and its 1px accent edge smears across two pixels, matching neither.
            Require(Settle(tile), "The tile comes to rest in the drawer within a second.");
            var accent = ((SolidColorBrush)Application.Current.FindResource("PrimaryBrush")).Color;
            string tileShot = Shoot(tile, "drawer-tile");
            var edge = LeftEdge(tile, accent);
            Require(edge.Hits >= 8, $"The drawer tile under the keyboard takes the accent edge: {edge.Hits} accent pixels down {edge.Where} ({tileShot}).");
            Press(Key.Enter);
            Require(saved == "v2:paste|delete|find|copy/spare", $"Enter in the drawer brings Copy back to the end of the card: {saved}.");
            Require(Focused() == "Copy" && OnCard(card) && CardBuilder.KeyboardCursor(card) is null, "Focus follows Copy back onto the card.");

            // Tab walks the card's tiles, Reset, the drawer's tiles and the X, then wraps to the first tile.
            var walked = new List<string?>();
            for (int i = 0; i < 7; i++) { Press(Key.Tab); walked.Add(Spot(card)); Require(Open(card), $"Tab to {Spot(card)} keeps the card open."); }
            Require(walked.SequenceEqual(new[] { ResetTip, "Spare", DoneTip, "Paste", "Delete", "Find", "Copy" }),
                $"Tab walks the whole card and drawer: {string.Join(", ", walked)}.");

            // The X shows its red face under the keyboard, and Reset its underline.
            Press(Key.Tab); Press(Key.Tab); Press(Key.Tab);
            Require(Spot(card) == DoneTip, "Tab reaches the X.");
            var done = (Button)CardBuilder.KeyboardCursor(card)!;
            string shot = Shoot(done, "x-keyboard");
            var red = ((SolidColorBrush)Application.Current.FindResource("CaptionCloseHoverBrush")).Color;
            // The glyph alone turns red, never a filled block (CardBuilder.CloseButton), so the red is counted across the X.
            int reddened = Count(done, red);
            Require(reddened >= 6, $"The X under the keyboard is drawn in the close hover red: {reddened} pixels of {red} ({shot}).");
            for (int i = 0; i < 5; i++) Press(Key.Tab);
            Require(Spot(card) == ResetTip, $"Tab reaches Reset, not {Spot(card)}.");
            Require(Count(done, red) == 0, "The X drops its red once the keyboard leaves it.");
            var reset = (Button)CardBuilder.KeyboardCursor(card)!;
            Require(reset.Content is TextBlock { TextDecorations: { Count: > 0 } }, "Reset under the keyboard is underlined.");
            Shoot(reset, "reset-keyboard");

            // Reset from the keyboard puts the default back and lands on the first tile.
            Press(Key.Enter);
            Require(saved is null, $"Enter on Reset restores the default layout: {saved}.");
            Require(Focused() == "Copy" && OnCard(card) && Open(card), $"After Reset focus is on the first tile, not {Spot(card)}.");
            Require(reset.Content is TextBlock { TextDecorations: null or { Count: 0 } }, "Reset drops its underline once the keyboard leaves it.");

            // The X from the keyboard ends editing and gives focus back to the pencil.
            for (int i = 0; i < 10 && Spot(card) != DoneTip; i++) Press(Key.Tab);
            Require(Spot(card) == DoneTip, "Tab reaches the X again.");
            Press(Key.Enter);
            Require(!CardBuilder.IsEditing(card), "Enter on the X ends editing.");
            Require(ReferenceEquals(Keyboard.FocusedElement, pencil), "The X hands focus back to the pencil.");
            Require(card.IsOpen, "Ending editing from the keyboard leaves the card open.");
        }
        finally
        {
            card.IsOpen = false;
            card.StaysOpen = false;
            window.Close();
        }
        Console.WriteLine("PASS: a customizable card's drawer, Reset and X all work from the keyboard.");
    }

    /// <summary>
    /// Esc leaves editing and puts the card back as it was when the pencil opened it. The next Esc closes the card, as it
    /// does on any card. The key goes to the card itself, so this needs no keyboard focus and runs on a hidden desktop.
    /// </summary>
    internal static void RunEscape()
    {
        // Closing the first pass's window would otherwise shut the test's app down before the second.
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        foreach (string? before in new[] { null, "v2:find|copy|paste|delete/spare" })
        {
            string? saved = before;
            var edit = new CardEdit(() => saved, value => saved = value) { DefaultHidden = t => t.Id == "spare", EditTip = EditTip, DoneTip = DoneTip, ResetTip = ResetTip };
            var card = CardBuilder.Menu();
            var host = new Border { Width = 640, Height = 420 };
            var window = new Window { Content = host, Width = 800, Height = 600, Left = -20000, Top = -20000, ShowInTaskbar = false, WindowStyle = WindowStyle.None };
            window.Show();
            try
            {
                var strip = Build(card, edit);
                card.PlacementTarget = host;
                card.Placement = PlacementMode.Bottom;
                card.IsOpen = true;
                Pump();
                var driver = Descendants(strip).Select(d => d.GetValue(CardBuilder.EditDriverProperty) as CardBuilder.EditDriver).First(d => d != null)!;
                var order = driver.Order();
                Descendants(strip).OfType<Button>().First(b => AutomationProperties.GetName(b) == EditTip).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Pump(400);
                Require(CardBuilder.IsEditing(card), "The pencil opens editing.");

                var copy = Descendants(strip).OfType<Button>().First(b => b.IsVisible && AutomationProperties.GetName(b) == "Copy");
                var at = copy.PointToScreen(new Point(copy.ActualWidth / 2, copy.ActualHeight / 2));
                Require(driver.Press(at), "The mouse takes hold of Copy.");
                driver.Release(at);
                Pump(400);
                Require(saved != before && !driver.Order().Contains("copy"), $"A click hides Copy: {saved}.");

                Escape(card);
                Require(!CardBuilder.IsEditing(card), "Esc leaves editing.");
                Require(card.IsOpen, "The first Esc leaves the card open.");
                Require(saved == before, $"Esc saves nothing: {saved ?? "nothing"} instead of {before ?? "nothing"}.");
                Require(driver.Order().SequenceEqual(order), $"The card is as it was: {string.Join(", ", driver.Order())}.");
                Escape(card);
                Require(!card.IsOpen, "The next Esc closes the card.");
            }
            finally
            {
                card.IsOpen = false;
                card.StaysOpen = false;
                window.Close();
            }
        }
        Console.WriteLine("PASS: Esc leaves a card's editing without saving it, and closes the card after that.");
    }

    private static void Escape(ContextMenu card)
    {
        var source = PresentationSource.FromVisual(card)!;
        var preview = new KeyEventArgs(Keyboard.PrimaryDevice, source, Environment.TickCount, Key.Escape) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
        card.RaiseEvent(preview);
        if (!preview.Handled) card.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, Environment.TickCount, Key.Escape) { RoutedEvent = Keyboard.KeyDownEvent });
        Pump(400);
    }

    private static Border Build(ContextMenu card, CardEdit edit)
    {
        card.Items.Clear();
        var tiles = new[]
        {
            new CardTile("", "Copy", "Ctrl+C", () => { }) { Id = "copy" },
            new CardTile("", "Paste", "Ctrl+V", () => { }) { Id = "paste" },
            new CardTile("", "Delete", "Del", () => { }) { Id = "delete" },
            new CardTile("", "Find", "Ctrl+F", () => { }) { Id = "find" },
            new CardTile("", "Spare", null, () => { }) { Id = "spare" },
        };
        var strip = CardBuilder.TileGroups(card, "Test card", new[] { tiles.Take(3), tiles.Skip(3) }, edit);
        card.Items.Add(CardBuilder.Slot(strip, new Thickness(0)));
        return strip;
    }

    // Kept out of the caller's frame, so nothing on the stack holds the first build alive.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference BuildAway(ContextMenu card, CardEdit edit) => new(Build(card, edit));

    private static int[] HandlerCounts(ContextMenu card)
    {
        var store = typeof(UIElement).GetProperty("EventHandlersStore", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(card);
        if (store is null) return [0, 0, 0, 0, 0, 0];
        var get = store.GetType().GetMethod("GetRoutedEventHandlers", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
        return new RoutedEvent[]
        {
            ContextMenu.ClosedEvent, UIElement.PreviewMouseDownEvent, UIElement.PreviewMouseMoveEvent,
            UIElement.PreviewMouseUpEvent, UIElement.PreviewMouseWheelEvent, UIElement.PreviewKeyDownEvent,
        }.Select(e => (get.Invoke(store, new object[] { e }) as RoutedEventHandlerInfo[])?.Length ?? 0).ToArray();
    }

    // A key press the way the keyboard delivers it to the focused element: preview first, then the key itself.
    private static void Press(Key key)
    {
        var target = (UIElement)Keyboard.FocusedElement;
        var source = PresentationSource.FromVisual(target) ?? throw new InvalidOperationException("The focused element is on screen.");
        var preview = new KeyEventArgs(Keyboard.PrimaryDevice, source, Environment.TickCount, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
        target.RaiseEvent(preview);
        if (!preview.Handled) target.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, Environment.TickCount, key) { RoutedEvent = Keyboard.KeyDownEvent });
        Pump(60);
    }

    private static string? Focused() => Keyboard.FocusedElement is DependencyObject d ? AutomationProperties.GetName(d) : null;

    // Where the keyboard is: the drawer spot under the cursor, else the focused element.
    private static string? Spot(ContextMenu card) => CardBuilder.KeyboardCursor(card) is { } el ? AutomationProperties.GetName(Face(el)) : Focused();

    private static Button Face(UIElement el) => Descendants(el).OfType<Button>().First();

    // Open, editing, and holding keyboard focus, which is what keeps WPF's menu code from shutting it.
    private static bool Open(ContextMenu card) => card.IsOpen && CardBuilder.IsEditing(card) && card.IsKeyboardFocusWithin;

    // On the card itself, as opposed to the drawer, which is a popup of its own.
    private static bool OnCard(ContextMenu card) => Keyboard.FocusedElement is Visual v && card.IsAncestorOf(v);

    private static Visual Top(Visual v)
    {
        while (VisualTreeHelper.GetParent(v) is Visual up) v = up;
        return v;
    }

    private static RenderTargetBitmap Render(Visual top)
    {
        var size = top is UIElement u ? u.RenderSize : new Size(400, 400);
        var bitmap = new RenderTargetBitmap(Math.Max(1, (int)Math.Ceiling(size.Width)), Math.Max(1, (int)Math.Ceiling(size.Height)), 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(top);
        return bitmap;
    }

    // The surface the element sits on, saved as a PNG for a look by eye.
    private static string Shoot(FrameworkElement el, string name)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(Render(Top(el))));
        string path = Path.Combine(Path.GetTempPath(), "ks-cardedit-" + name + ".png");
        using (var file = File.Create(path)) encoder.Save(file);
        Console.WriteLine("SHOT: " + path);
        return path;
    }

    // Pixels inside the element drawn in the color, counting the antialiased ones: a thin glyph stroke is the color laid
    // over the background at partial coverage, so a pixel counts when it sits on the line from the background (the
    // element's corner) to the color, at least 30% of the way.
    private static int Count(FrameworkElement el, Color color)
    {
        var top = Top(el);
        var r = el.TransformToAncestor(top).TransformBounds(new Rect(el.RenderSize));
        var bitmap = Render(top);
        int x0 = Math.Max(0, (int)r.Left), y0 = Math.Max(0, (int)r.Top);
        int w = Math.Min(bitmap.PixelWidth, (int)Math.Ceiling(r.Right)) - x0, h = Math.Min(bitmap.PixelHeight, (int)Math.Ceiling(r.Bottom)) - y0;
        if (w <= 0 || h <= 0) return 0;
        var px = new byte[w * h * 4];
        bitmap.CopyPixels(new Int32Rect(x0, y0, w, h), px, w * 4, 0);
        double bgR = px[2], bgG = px[1], bgB = px[0];
        int hits = 0;
        for (int i = 0; i < px.Length; i += 4)
        {
            double a = (px[i + 2] - bgR) / (color.R - bgR);
            if (a < 0.3 || a > 1.1) continue;
            if (Math.Abs(px[i + 1] - (bgG + a * (color.G - bgG))) <= 12 && Math.Abs(px[i] - (bgB + a * (color.B - bgB))) <= 12) hits++;
        }
        return hits;
    }

    // Accent pixels down the element's left edge, a pixel either side, over the part of it the surface shows.
    private static (int Hits, string Where) LeftEdge(FrameworkElement el, Color color)
    {
        var top = Top(el);
        var r = el.TransformToAncestor(top).TransformBounds(new Rect(el.RenderSize));
        var bitmap = Render(top);
        int x0 = Math.Max(0, (int)Math.Round(r.Left) - 1), x1 = Math.Min(bitmap.PixelWidth - 1, (int)Math.Round(r.Left) + 1);
        int y0 = Math.Max(0, (int)r.Top + 6), y1 = Math.Min(bitmap.PixelHeight - 1, (int)r.Bottom - 6);
        int hits = 0;
        var px = new byte[4];
        Vector3D At(int x, int y)
        {
            bitmap.CopyPixels(new Int32Rect(x, y, 1, 1), px, 4, 0);
            return new Vector3D(px[2], px[1], px[0]);
        }
        // The side of a cut tile leans, so its line is spread over two pixels. A row counts when they add up to most of a line.
        for (int y = y0; y <= y1; y++)
        {
            Vector3D face = At(x1 + 4, y), line = new Vector3D(color.R, color.G, color.B) - face;
            double drawn = 0;
            for (int x = x0; x <= x1; x++) drawn += Math.Max(0, Vector3D.DotProduct(At(x, y) - face, line) / line.LengthSquared);
            if (drawn >= 0.7) hits++;
        }
        return (hits, $"x {x0}-{x1}, y {y0}-{y1} of {r}");
    }

    private static bool Near(Color a, Color b) =>
        Math.Abs(a.R - b.R) <= 10 && Math.Abs(a.G - b.G) <= 10 && Math.Abs(a.B - b.B) <= 10;

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        yield return root;
        int n = root is Visual ? VisualTreeHelper.GetChildrenCount(root) : 0;
        if (n == 0) foreach (var c in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>()) foreach (var d in Descendants(c)) yield return d;
        else for (int i = 0; i < n; i++) foreach (var d in Descendants(VisualTreeHelper.GetChild(root, i))) yield return d;
    }

    // Waits until the element's place on its surface holds still across two reads, a second at most.
    private static bool Settle(FrameworkElement el)
    {
        Rect last = Rect.Empty;
        for (int i = 0; i < 20; i++)
        {
            Pump(50);
            var now = el.TransformToAncestor(Top(el)).TransformBounds(new Rect(el.RenderSize));
            if (now == last) return true;
            last = now;
        }
        return false;
    }

    private static void Pump(int ms = 200)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
