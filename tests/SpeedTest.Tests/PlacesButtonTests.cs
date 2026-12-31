using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using KillerScan.Controls;
using KillerScan.Services;
using KillerScan.Shell;

/// <summary>
/// The Places sidebar's split button in the real window: New Place on the left, and an arrow half that opens a card with
/// New Place and Import Place. The words show in full in every language, also in the narrowest sidebar a drag allows.
/// Set KS_SURFACE_SHOTS to keep pictures.
/// </summary>
internal static class PlacesButtonTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic;

    internal static void Run(MainWindow window)
    {
        var wrong = new List<string>();
        int seen = 0;
        string? shots = Environment.GetEnvironmentVariable("KS_SURFACE_SHOTS");
        var add = (Button)window.FindName("NewLocationButton");
        if (window.FindName("NewLocationMenuButton") is not Button arrow || window.FindName("NewLocationLabel") is not TextBlock label)
            throw new InvalidOperationException("The Places sidebar has no New Place button with an arrow half.");
        window.WindowState = WindowState.Normal;
        window.Left = window.Top = 0; window.Width = 1500; window.Height = 1000;
        Call("ShowSidebarSection", "locations");
        RealAppHost.Pump(700);

        // The kit's filled button, both halves, cut as one piece with a slanted slit of even width. 98SE has two square halves.
        foreach (var theme in new[] { Theme.Dark, Theme.TrashPolka, Theme.SE98 })
        {
            AppDoors.Theme(window, theme);
            RealAppHost.Pump(400);
            object kit = Application.Current.FindResource("PrimaryButton");
            Check($"{theme}, the face", ReferenceEquals(add.Style, kit) && ReferenceEquals(arrow.Style, kit), "a half isn't the kit's filled button");
            Check($"{theme}, square corners", Corner(add, "border") == new CornerRadius(0) && Corner(arrow, "border") == new CornerRadius(0),
                $"New Place has {Corner(add, "border")}, the arrow {Corner(arrow, "border")}");
            foreach (var (one, other) in new[] { (add, arrow), (Scan("ScanBtn"), Scan("ScanMenuButton")) })
            {
                CutFace left = (CutFace)one.Template.FindName("border", one), right = (CutFace)other.Template.FindName("border", other);
                if (theme == Theme.SE98) { Check($"98SE, {one.Name}", !left.IsCut && !right.IsCut, "a half is cut"); continue; }
                Point[] a = [.. left.Corners().Select(p => left.TranslatePoint(p, window))], b = [.. right.Corners().Select(p => right.TranslatePoint(p, window))];
                double upper = b[0].X - a[1].X, lower = b[3].X - a[2].X, lean = Math.Abs(a[1].X - a[2].X);
                Check($"{theme}, the slit of {one.Name}", Math.Abs(upper - lower) < 0.3 && upper is > 1.5 and < 4 && lean > 1, $"it is {upper:0.##} wide at the top and {lower:0.##} at the foot, and leans by {lean:0.##}");
            }
        }
        AppDoors.Theme(window, Theme.Dark);

        foreach (double size in new[] { 1.0, 1.25, 2.0 })
        {
            AppDoors.AppSize(window, size);
            RealAppHost.Pump(400);
            Rect one = Box(add), two = Box(arrow);
            Check($"the button at {size * 100:0}%", Near(one.Height, 30 * size) && Near(two.Height, 30 * size) && Near(two.Width, 22 * size) && Near(two.Left - one.Right, size),
                $"New Place is {one.Height:0.#} high, the arrow {two.Width:0.#} by {two.Height:0.#}, {two.Left - one.Right:0.#} apart");
            CardUnderArrow($"at {size * 100:0}%");
        }
        AppDoors.AppSize(window, 1);
        Call("SelectSidebarSide", true, false);
        RealAppHost.Pump(500);
        CardUnderArrow("with the sidebar on the right");
        Call("SelectSidebarSide", false, false);
        RealAppHost.Pump(500);

        // Every language, first in the width the sidebar opens with and then in the narrowest one.
        var home = LocaleManager.Current;
        var grip = (Thumb)window.FindName("SidebarResizeGrip");
        foreach (bool dragged in new[] { false, true })
            foreach (var theme in new[] { Theme.Dark, Theme.SE98 })
            {
                AppDoors.Theme(window, theme);
                foreach (double size in new[] { 1.0, 1.25 })
                {
                    AppDoors.AppSize(window, size);
                    foreach (Locale language in Enum.GetValues(typeof(Locale)))
                    {
                        LocaleManager.Apply(language);
                        RealAppHost.Pump(60);
                        if (dragged) grip.RaiseEvent(new DragDeltaEventArgs(-400, 0) { RoutedEvent = Thumb.DragDeltaEvent });
                        window.UpdateLayout();
                        string word = LocaleManager.Loc("Str_Loc_NewTitle"), at = $"{language} in {theme} at {size * 100:0}%{(dragged ? ", narrowest" : "")}";
                        double room = add.ActualWidth;
                        add.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                        double needs = add.DesiredSize.Width;
                        add.InvalidateMeasure();
                        window.UpdateLayout();
                        Check(at, label.Text == word && needs <= room + 0.01, $"\"{label.Text}\" for \"{word}\" needs {needs:0.#} of {room:0.#}");
                        // The arrow opens a card with more than Import Place, so it's named after the card.
                        string options = LocaleManager.Loc("Str_Loc_Options");
                        bool own = language == Locale.EnUS ? options == "Place options" : options is not ("" or "Str_Loc_Options" or "Place options");
                        Check(at + ", names", own && AutomationProperties.GetName(add) == word && AutomationProperties.GetName(arrow) == options && Equals(arrow.ToolTip, options),
                            $"a screen reader reads \"{AutomationProperties.GetName(add)}\" and \"{AutomationProperties.GetName(arrow)}\"");
                        if (language is Locale.EnUS or Locale.KkKZ or Locale.FaIR or Locale.UkUA) Shot($"{theme}-{size * 100:0}-{language}{(dragged ? "-narrow" : "")}");
                        if (language == Locale.FaIR && !dragged && theme == Theme.Dark) CardUnderArrow($"in Persian at {size * 100:0}%");
                    }
                }
            }
        // A sidebar left narrow in a short language grows by itself for a longer one.
        AppDoors.AppSize(window, 1);
        LocaleManager.Apply(Locale.ZhCN);
        RealAppHost.Pump(60);
        grip.RaiseEvent(new DragDeltaEventArgs(-400, 0) { RoutedEvent = Thumb.DragDeltaEvent });
        window.UpdateLayout();
        double narrow = add.ActualWidth;
        LocaleManager.Apply(Locale.PlPL);
        RealAppHost.Pump(200);
        Check("a longer language in a narrow sidebar", add.ActualWidth > narrow, $"the button stays {add.ActualWidth:0.#} wide");
        LocaleManager.Apply(home);
        AppDoors.Theme(window, Theme.Dark);
        RealAppHost.Pump(400);

        // Import asks for a file, as the button beside New did.
        AppDoors.Click(arrow);
        RealAppHost.Pump(500);
        var card = arrow.ContextMenu!;
        bool asked = false;
        var watch = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        watch.Tick += (_, _) => { if (Application.Current.Windows.OfType<FileDialog>().FirstOrDefault() is { } dialog) { asked = true; watch.Stop(); dialog.Close(); } };
        watch.Start();
        AppDoors.Click(AppDoors.CardTiles(card).Single(t => t.Tile.Id == "Import").Button);
        RealAppHost.Pump(1500);
        watch.Stop();
        Check("Import", asked && !card.IsOpen, $"it asked for a file: {asked}, the card is open: {card.IsOpen}");

        // The press that closes the card reaches the arrow too, and leaves it closed.
        AppDoors.Click(arrow);
        RealAppHost.Pump(500);
        Press(card, Mouse.PreviewMouseDownOutsideCapturedElementEvent, 1000);
        AppDoors.Close(card);
        Check("a second click", Press(arrow, UIElement.PreviewMouseLeftButtonDownEvent, 1000), "it opens the card again");
        Check("the click after it", !Press(arrow, UIElement.PreviewMouseLeftButtonDownEvent, 1200), "it doesn't reach the arrow");

        if (wrong.Count > 0) throw new InvalidOperationException($"{wrong.Count} of {seen} New Place button checks fail:\n  " + string.Join("\n  ", wrong.Take(40)));
        Console.WriteLine($"PASS: the Places sidebar's New Place button and its card ({seen} checks).");

        void CardUnderArrow(string when)
        {
            AppDoors.Click(arrow);
            RealAppHost.Pump(600);
            if (arrow.ContextMenu is not { IsOpen: true } menu) { Check("the card " + when, false, "the arrow opened nothing"); return; }
            var tiles = AppDoors.CardTiles(menu).Select(t => t.Tile.Id).ToList();
            Check("the card " + when, tiles.SequenceEqual(new[] { "New", "Import" }), "it has " + string.Join(", ", tiles));
            Rect face = OnScreen((FrameworkElement)menu.Template.FindName("MenuRoot", menu)), from = OnScreen(arrow);
            Check("the card's place " + when, face.Top - from.Bottom is > 0 and < 5 && face.Left < from.Right && face.Right > from.Left,
                $"the arrow is at {from}, the card at {face}");
            RealAppHost.Save(RealAppHost.Capture(menu), shots, "place-card-" + when.Replace(' ', '-').Replace("%", ""));
            AppDoors.Close(menu);
            AppDoors.SettleMenus();
        }
        void Check(string what, bool good, string seenThere) { seen++; if (!good) wrong.Add($"{what}: {seenThere}"); }
        void Shot(string name) => RealAppHost.Save(RealAppHost.Capture(window), shots, "place-button-" + name);
        void Call(string name, params object[] with) => typeof(MainWindow).GetMethod(name, Any)!.Invoke(window, with);
        Rect Box(FrameworkElement e) => e.TransformToAncestor(window).TransformBounds(new Rect(e.RenderSize));
        static bool Near(double a, double b) => Math.Abs(a - b) <= 1.1;
        Button Scan(string name) => AppDoors.Descendants(window).OfType<Button>().First(button => button.Name == name && button.IsVisible);
        static CornerRadius Corner(Button button, string part) => ((Border)button.Template.FindName(part, button)).CornerRadius;
        static Rect OnScreen(FrameworkElement e) => new(e.PointToScreen(new Point()), e.PointToScreen(new Point(e.ActualWidth, e.ActualHeight)));
        static bool Press(UIElement on, RoutedEvent routed, int time)
        {
            var args = new MouseButtonEventArgs(Mouse.PrimaryDevice, time, MouseButton.Left) { RoutedEvent = routed };
            on.RaiseEvent(args);
            return args.Handled;
        }
    }
}
