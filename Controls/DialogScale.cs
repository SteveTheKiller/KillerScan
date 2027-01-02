using System;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

// ============================================================
// A DIALOG AT THE APP'S SIZE
//
// The app size (Shell/AppScale.cs) scales what is in the main window. A dialog is a window of its own, so it has to be
// told. The main window says its size with SetAppSize each time it changes, and a dialog reads it from the window it
// opens over:
//
//   var dialog = new SomeDialog { Owner = window };
//   DialogScale.Apply(dialog);
//   dialog.ShowDialog();
//
// Call it once the dialog has its size, its limits, its content and its Owner, and before it is shown. One whose content isn't
// the window's whole Content names it: Apply(dialog, content, DialogScale.Of(window)). One without an owner, such as a question
// from the tray, takes the size that the app said last.
//
// Rules:
//   - The content is scaled as one, and the window's size and limits grow with it.
//   - A dialog grows no further than the screen it opens on, so its buttons stay in reach. One that is as tall as its
//     content is looked at again when that content changes.
//   - A dialog that says how tall it may get (MaxHeight) scrolls beyond that, so only its width stops it.
//   - It is never made smaller than it is at 100% to fit a screen. Only an app size below 100% makes it smaller.
//   - ownSize is for a dialog that sets its own size, such as one that opens at the size it was left at. Only its content
//     is scaled.
//   - shrinks is for one whose content gives way down to its MinWidth and MinHeight, such as a file list. Only those have to fit
//     on the screen, and the window stops at the screen's edge. One that remembers its size keeps it divided by Drawn, so it
//     doesn't grow at every opening.
//   - At 100% nothing is touched.
//   - A dialog that already scales its content by itself drops that first, or it grows twice.
// ============================================================
namespace KillerFamily.Windowing
{
    public static class DialogScale
    {
        // What a dialog's own frame and shadow can take beside its content.
        private const double Edge = 28;

        private static readonly ConditionalWeakTable<Window, StrongBox<double>> AppSizes = new ConditionalWeakTable<Window, StrongBox<double>>();
        private static readonly ConditionalWeakTable<Window, Dialog> Dialogs = new ConditionalWeakTable<Window, Dialog>();

        private sealed class Dialog
        {
            public Dialog(Window window, FrameworkElement content, Func<Window, Size> screen)
            {
                Window = window; Content = content; Screen = screen;
                Width = window.Width; Height = window.Height;
                MinWidth = window.MinWidth; MinHeight = window.MinHeight;
                MaxWidth = window.MaxWidth; MaxHeight = window.MaxHeight;
            }

            public Window Window { get; }
            public FrameworkElement Content { get; }
            public Func<Window, Size> Screen { get; }
            public double Width { get; }
            public double Height { get; }
            public double MinWidth { get; }
            public double MinHeight { get; }
            public double MaxWidth { get; }
            public double MaxHeight { get; }
            public double Wanted { get; set; } = 1;
            public double Scale { get; set; } = 1;
            public bool OwnSize { get; set; }
            public bool Shrinks { get; set; }
            public bool Fitting { get; set; }

            public bool FollowsItsContent => double.IsNaN(Height) && double.IsInfinity(MaxHeight);
        }

        /// <summary>The main window says how large the app is drawn.</summary>
        public static void SetAppSize(Window main, double scale)
        {
            AppSizes.GetValue(main, _ => new StrongBox<double>(1)).Value = scale;
            _last = scale;
        }

        // For a dialog without an owner, such as a question asked from the tray.
        private static double _last = 1;

        /// <summary>The app size of a window, or of the nearest one up its owners that has one, else the one the app said last.</summary>
        public static double Of(Window? owner)
        {
            for (Window? window = owner; window != null; window = window.Owner as Window)
                if (AppSizes.TryGetValue(window, out var size)) return size.Value;
            return _last;
        }

        /// <summary>The scale a dialog is drawn at, which its screen can hold below the app's.</summary>
        public static double Drawn(Window dialog) => Dialogs.TryGetValue(dialog, out var known) ? known.Scale : 1;

        /// <summary>For a dialog that sizes itself: takes the width it needs at the scale it is drawn at, and lowers the scale when
        /// the screen is narrower than that. Returns the scale it is drawn at now.</summary>
        public static double FitWidth(Window dialog, double needed)
        {
            if (!Dialogs.TryGetValue(dialog, out var known)) return 1;
            double room = known.Screen(dialog).Width;
            if (known.Scale > 1 && needed > room) Draw(known, Math.Max(1, known.Scale * room / needed));
            return known.Scale;
        }

        /// <summary>Draws a dialog at the app size of the window it opens over, with everything in it.</summary>
        public static void Apply(Window dialog)
        {
            if (dialog.Content is FrameworkElement content) Apply(dialog, content, Of(dialog.Owner as Window));
        }

        /// <summary>Scales a dialog's content as one and grows the window with it.</summary>
        public static void Apply(Window dialog, FrameworkElement content, double scale, bool ownSize = false, bool shrinks = false)
            => Apply(dialog, content, scale, ownSize, shrinks, RoomFor);

        internal static void Apply(Window dialog, FrameworkElement content, double scale, bool ownSize, bool shrinks, Func<Window, Size> screen)
        {
            if (double.IsNaN(scale) || double.IsInfinity(scale) || scale <= 0) return;
            if (!Dialogs.TryGetValue(dialog, out var known))
            {
                if (scale == 1) return;
                known = new Dialog(dialog, Scalable(dialog, content), screen);
                Dialogs.Add(dialog, known);
                var made = known;
                made.Content.SizeChanged += (_, _) => Fit(made);
                // It grows downward from where it opened, so it is brought back up onto its screen. A moment later, because the
                // window itself still has its old height here.
                dialog.SizeChanged += (_, e) =>
                {
                    if (made.Scale > 1 && dialog.IsLoaded && dialog.SizeToContent != SizeToContent.Manual && e.NewSize.Height > e.PreviousSize.Height)
                        dialog.Dispatcher.BeginInvoke(new Action(() => { if (dialog.IsLoaded) WorkAreaFit.Fit(dialog, keepMargin: false); }));
                };
            }
            known.Wanted = scale;
            known.OwnSize = ownSize;
            known.Shrinks = shrinks;
            Draw(known, Best(known));
        }

        /// <summary>The largest scale, up to the app's, at which the whole dialog is on its screen.</summary>
        private static double Best(Dialog dialog)
        {
            if (dialog.OwnSize || dialog.Wanted <= 1) return dialog.Wanted;
            Size screen = dialog.Screen(dialog.Window);
            double width = double.IsNaN(dialog.Width) || dialog.Shrinks ? dialog.MinWidth : dialog.Width;
            double height = double.IsNaN(dialog.Height) || dialog.Shrinks ? dialog.MinHeight : dialog.Height;
            if (dialog.FollowsItsContent && CanMeasure(dialog.Content))
            {
                Size natural = Natural(dialog);
                width = Math.Max(width, Math.Min(natural.Width + Edge, dialog.MaxWidth));
                height = Math.Max(height, natural.Height + Edge);
            }
            double best = dialog.Wanted;
            if (width > 0) best = Math.Min(best, screen.Width / width);
            if (height > 0) best = Math.Min(best, screen.Height / height);
            return Math.Max(1, best);
        }

        /// <summary>What the content takes at 100%, with all the height it wants.</summary>
        private static Size Natural(Dialog dialog)
        {
            var kept = dialog.Content.LayoutTransform;
            dialog.Fitting = true;
            try
            {
                dialog.Content.LayoutTransform = Transform.Identity;
                double width = double.IsNaN(dialog.Width) ? dialog.MaxWidth : dialog.Width;
                dialog.Content.Measure(new Size(double.IsInfinity(width) ? width : Math.Max(0, width - Edge), double.PositiveInfinity));
                return dialog.Content.DesiredSize;
            }
            finally
            {
                dialog.Content.LayoutTransform = kept;
                dialog.Content.InvalidateMeasure();
                // Left to itself the content is measured again with the endless height it just had.
                (VisualTreeHelper.GetParent(dialog.Content) as UIElement)?.InvalidateMeasure();
                dialog.Fitting = false;
            }
        }

        private static void Draw(Dialog dialog, double scale)
        {
            dialog.Scale = scale;
            dialog.Content.LayoutTransform = scale == 1 ? Transform.Identity : new ScaleTransform(scale, scale);
            // Letters snapped to whole pixels go soft at a scale, as in the main window (Shell/AppScale.cs).
            if (scale == 1)
            {
                dialog.Content.ClearValue(TextOptions.TextFormattingModeProperty);
                // WPF hands a visual only a stated value, so clearing alone would leave the letters gray (Shell/AppScale.cs).
                TextOptions.SetTextRenderingMode(dialog.Content, default);
                dialog.Content.ClearValue(TextOptions.TextRenderingModeProperty);
            }
            else
            {
                TextOptions.SetTextFormattingMode(dialog.Content, TextFormattingMode.Ideal);
                TextOptions.SetTextRenderingMode(dialog.Content, TextRenderingMode.Grayscale);
            }

            Window window = dialog.Window;
            double by = dialog.OwnSize ? 1 : scale;
            Size screen = by == 1 ? new Size(double.PositiveInfinity, double.PositiveInfinity) : dialog.Screen(window);
            window.MinWidth = Math.Min(dialog.MinWidth * by, screen.Width);
            window.MinHeight = Math.Min(dialog.MinHeight * by, screen.Height);
            window.MaxWidth = Math.Max(window.MinWidth, double.IsInfinity(dialog.MaxWidth) ? dialog.MaxWidth : Math.Min(dialog.MaxWidth * by, screen.Width));
            window.MaxHeight = Math.Max(window.MinHeight, double.IsInfinity(dialog.MaxHeight) ? dialog.MaxHeight : Math.Min(dialog.MaxHeight * by, screen.Height));
            if (!double.IsNaN(dialog.Width)) window.Width = dialog.Shrinks ? Math.Min(dialog.Width * by, screen.Width) : dialog.Width * by;
            if (!double.IsNaN(dialog.Height)) window.Height = dialog.Shrinks ? Math.Min(dialog.Height * by, screen.Height) : dialog.Height * by;
        }

        // The content of a dialog that is as tall as what is in it has changed.
        private static void Fit(Dialog dialog)
        {
            if (dialog.Fitting || dialog.OwnSize || dialog.Wanted <= 1 || !dialog.FollowsItsContent) return;
            double best = Best(dialog);
            if (Math.Abs(best - dialog.Scale) <= .002) return;
            Draw(dialog, best);
#if !NET48 && !WINDOWS
            bool opening = !dialog.Window.IsLoaded && dialog.Window.WindowStartupLocation != WindowStartupLocation.Manual;
            dialog.Window.Dispatcher.BeginInvoke(new Action(() => Again(dialog, opening)));
#endif
        }

#if !NET48 && !WINDOWS
        /// <summary>On Linux a window keeps the width it had when its layout began, whatever is set meanwhile. So it is told again
        /// afterwards, and one that was just put in the middle stays there.</summary>
        private static void Again(Dialog dialog, bool opening)
        {
            Window window = dialog.Window;
            if (!window.IsVisible) return;
            double was = window.ClientSize.Width;
            Draw(dialog, dialog.Scale);
            double over = was - window.Width;
            if (opening && Math.Abs(over) >= 1) window.Position = window.Position.WithX(window.Position.X + (int)Math.Round(over / 2 * window.DesktopScaling));
        }
#endif

        private static Size RoomFor(Window dialog) => RoomOf(dialog.Owner as Window ?? dialog);

        private static Size RoomOf(Window? window)
            => (window == null ? null : WorkAreaFit.Room(window)) ?? new Size(SystemParameters.WorkArea.Width, SystemParameters.WorkArea.Height);

        /// <summary>How wide a menu's card can be and still stand beside the icon rail, in the window's own units. FlyoutPlacement.cs says
        /// it for every menu of the rail, which then grows no further than that.</summary>
        public static readonly DependencyProperty PaneRoomProperty = DependencyProperty.RegisterAttached(
            "PaneRoom", typeof(double), typeof(DialogScale), new PropertyMetadata(double.PositiveInfinity));

        private static double MenuRoom(ContextMenu menu, double wide, Thickness halo)
            => menu.GetValue(PaneRoomProperty) is double room && wide > halo.Left + halo.Right ? room / (wide - halo.Left - halo.Right) : double.PositiveInfinity;

        // ---- Tooltips ----
        // A tooltip is a window of its own too, so every one is drawn at the app size of the window it belongs to, as far as the
        // screen holds it. Nothing has to be called for it.
        static DialogScale()
        {
            WatchTips();
            WatchMenus();
        }

        /// <summary>The size a tooltip is drawn at, from what it takes at 100%.</summary>
        private static double TipScale(Window? window, Func<Size> natural)
        {
            double scale = Of(window);
            if (scale <= 1) return scale;
            Size room = RoomOf(window), size = natural();
            if (size.Width > 0) scale = Math.Min(scale, room.Width / size.Width);
            if (size.Height > 0) scale = Math.Min(scale, room.Height / size.Height);
            return Math.Max(1, scale);
        }

        /// <summary>A margin isn't scaled with what is inside it, and a card draws its shadow there, so the window's content goes into
        /// a grid that is scaled instead. On Linux only a grid takes a scale at all.</summary>
        private static FrameworkElement Scalable(Window dialog, FrameworkElement content)
        {
            if ((content is Grid && content.Margin == default) || !ReferenceEquals(dialog.Content, content)) return content;
            var scaled = new Grid();
            dialog.Content = null;
            scaled.Children.Add(content);
            dialog.Content = scaled;
            return scaled;
        }

#if NET48 || WINDOWS
        private static bool CanMeasure(FrameworkElement content) => true;

        private static void WatchTips() => EventManager.RegisterClassHandler(typeof(ToolTip), ToolTip.OpenedEvent, new RoutedEventHandler((sender, _) =>
        {
            var tip = (ToolTip)sender;
            tip.ClearValue(FrameworkElement.LayoutTransformProperty);
            double scale = TipScale(tip.PlacementTarget is { } target ? Window.GetWindow(target) : null, () =>
            {
                tip.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                return tip.DesiredSize;
            });
            if (scale != 1) tip.LayoutTransform = new ScaleTransform(scale, scale);
        }));

        // ---- Menus and cards ----
        // They are windows of their own as well. The room for the shadow grows with a menu, so its place is moved back by as much,
        // and its near corner stays where it was. A placement callback reads the size it is drawn at from MenuScale. One that is
        // taller than the screen scrolls, so only the screen's width stops it. Closing puts back what the menu had, because most
        // are kept and opened again.
        private static readonly DependencyProperty[] MenuParts =
        {
            FrameworkElement.LayoutTransformProperty, FrameworkElement.MaxHeightProperty, ContextMenu.HorizontalOffsetProperty,
            ContextMenu.VerticalOffsetProperty, TextOptions.TextFormattingModeProperty,
        };
        private static readonly ConditionalWeakTable<ContextMenu, object[]> MenuHad = new ConditionalWeakTable<ContextMenu, object[]>();

        /// <summary>The scale a menu is drawn at.</summary>
        public static double MenuScale(ContextMenu menu) => menu.LayoutTransform is ScaleTransform drawn ? drawn.ScaleX : 1;

        private static void WatchMenus()
        {
            EventManager.RegisterClassHandler(typeof(ContextMenu), ContextMenu.OpenedEvent, new RoutedEventHandler((sender, e) =>
            {
                if (ReferenceEquals(e.OriginalSource, sender)) ScaleMenu((ContextMenu)sender);
            }));
            EventManager.RegisterClassHandler(typeof(ContextMenu), ContextMenu.ClosedEvent, new RoutedEventHandler((sender, e) =>
            {
                if (ReferenceEquals(e.OriginalSource, sender)) MenuAsItWas((ContextMenu)sender);
            }));
        }

        private static void ScaleMenu(ContextMenu menu)
        {
            MenuAsItWas(menu);
            Window? window = menu.PlacementTarget is { } target ? Window.GetWindow(target) : null;
            double scale = Of(window);
            Thickness halo = menu.Template?.FindName("MenuRoot", menu) is FrameworkElement card ? card.Margin : default;
            if (scale > 1 && menu.ActualWidth > 0) scale = Math.Max(1, Math.Min(MenuRoom(menu, menu.ActualWidth, halo), Math.Min(scale, RoomOf(window).Width / menu.ActualWidth)));
            if (scale == 1) return;

            var had = new object[MenuParts.Length];
            for (int i = 0; i < had.Length; i++) had[i] = menu.ReadLocalValue(MenuParts[i]);
            MenuHad.Add(menu, had);
            menu.LayoutTransform = new ScaleTransform(scale, scale);
            TextOptions.SetTextFormattingMode(menu, TextFormattingMode.Ideal);
            // Current values, so that whoever else keeps a menu's place, such as ContextMenuFlip, still finds the menu's own.
            double around = halo.Top + halo.Bottom;
            if (!double.IsInfinity(menu.MaxHeight)) menu.SetCurrentValue(FrameworkElement.MaxHeightProperty, Math.Max(0, menu.MaxHeight - around) / scale + around);
            if (menu.Placement == System.Windows.Controls.Primitives.PlacementMode.Custom)
            {
                // Its own rule goes by its size, and WPF doesn't always ask again after the size has changed. A new offset makes it ask.
                double offset = menu.HorizontalOffset;
                menu.UpdateLayout();
                menu.SetCurrentValue(ContextMenu.HorizontalOffsetProperty, offset + 1);
                menu.SetCurrentValue(ContextMenu.HorizontalOffsetProperty, offset);
                return;
            }
            // Right to left WPF turns the distance from a control around, but not the one from the pointer or from the screen's corner.
            bool turned = menu.Placement is not (System.Windows.Controls.Primitives.PlacementMode.Mouse or System.Windows.Controls.Primitives.PlacementMode.MousePoint
                or System.Windows.Controls.Primitives.PlacementMode.Absolute or System.Windows.Controls.Primitives.PlacementMode.AbsolutePoint);
            double side = menu.FlowDirection != FlowDirection.RightToLeft ? halo.Left : turned ? halo.Right : -halo.Right;
            // WPF counts the distance from a control in that control's own units, which are larger in a page or a card that grows.
            double own = turned ? ScaleOf(menu.PlacementTarget) : 1;
            menu.SetCurrentValue(ContextMenu.HorizontalOffsetProperty, menu.HorizontalOffset - side * (scale / own - 1));
            menu.SetCurrentValue(ContextMenu.VerticalOffsetProperty, menu.VerticalOffset - halo.Top * (scale / own - 1));
        }

        /// <summary>How much larger than its own units a control is drawn in its window.</summary>
        private static double ScaleOf(UIElement? control)
        {
            if (control == null || PresentationSource.FromVisual(control)?.RootVisual is not { } root || root == control) return 1;
            double drawn = control.TransformToAncestor(root) is Transform to ? new Vector(to.Value.M11, to.Value.M12).Length : 1;
            return drawn > 0 ? drawn : 1;
        }

        private static void MenuAsItWas(ContextMenu menu)
        {
            if (!MenuHad.TryGetValue(menu, out var had)) return;
            MenuHad.Remove(menu);
            for (int i = 0; i < had.Length; i++)
                if (had[i] == DependencyProperty.UnsetValue) menu.ClearValue(MenuParts[i]);
                else menu.SetValue(MenuParts[i], had[i]);
        }
#else
        /// <summary>On Linux text that is measured before it is in a window can stay black. The window's first layout, before it is
        /// shown, looks at the dialog again.</summary>
        private static bool CanMeasure(FrameworkElement content) => Avalonia.VisualTree.VisualExtensions.IsAttachedToVisualTree(content);

        // Its template (Linux/Kit/ScrollBar.axaml.txt) holds everything in a part that takes a scale. The template comes with the
        // first layout, and a tooltip that opens again still has it.
        private static void WatchTips() => Avalonia.Controls.Primitives.Popup.ChildProperty.Changed.AddClassHandler<Avalonia.Controls.Primitives.Popup>((_, change) =>
        {
            if (change.NewValue is not Avalonia.Controls.ToolTip tip) return;
            tip.TemplateApplied -= TipShown; tip.TemplateApplied += TipShown;
            tip.AttachedToVisualTree -= TipShown; tip.AttachedToVisualTree += TipShown;
        });

        private static void TipShown(object? sender, EventArgs e)
        {
            var tip = (Avalonia.Controls.ToolTip)sender!;
            Avalonia.Controls.LayoutTransformControl? host = null;
            foreach (var part in Avalonia.VisualTree.VisualExtensions.GetVisualChildren(tip)) host ??= part as Avalonia.Controls.LayoutTransformControl;
            if (host == null) return;
            host.LayoutTransform = null;
            var target = (tip.Parent as Avalonia.Controls.Primitives.Popup)?.PlacementTarget;
            double scale = TipScale(target == null ? null : KillerFamily.Compat.ContextMenu.RootOf(target) as Window, () =>
            {
                host.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                return host.DesiredSize;
            });
            if (scale != 1) host.LayoutTransform = new Avalonia.Media.ScaleTransform(scale, scale);
        }

        // ---- Menus and cards ----
        // As on Windows, a menu's near corner stays where it was. Avalonia hands a menu's place to its popup each time it opens, so
        // nothing has to be put back. The popup itself takes a scale, and so does every popup that opens from inside a menu: its
        // submenus, a tile's flyout, a card's drawer and the list of a drop-down in it.
        /// <summary>The scale a menu is drawn at.</summary>
        public static double MenuScale(KillerFamily.Compat.ContextMenu menu)
            => HostOf(menu) is { } host ? HostScale(host) : 1;

        /// <summary>What holds a popup's content: a window of its own, or a layer in the app's window.</summary>
        private static Avalonia.Visual? HostOf(Avalonia.Visual inside)
        {
            foreach (var around in Avalonia.VisualTree.VisualExtensions.GetVisualAncestors(inside))
                if (around is Avalonia.Controls.Primitives.PopupRoot or Avalonia.Controls.Primitives.OverlayPopupHost) return around;
            return null;
        }

        private static double HostScale(Avalonia.Visual host)
            => (host is Avalonia.Controls.Primitives.PopupRoot window ? window.Transform : ((Avalonia.Controls.Primitives.OverlayPopupHost)host).Transform)
                is Avalonia.Media.ScaleTransform drawn ? drawn.ScaleX : 1;

        private static void WatchMenus() => Avalonia.Controls.Primitives.Popup.IsOpenProperty.Changed.AddClassHandler<Avalonia.Controls.Primitives.Popup>((popup, change) =>
        {
            if (change.NewValue is not true)
            {
                if (popup.Child is { } closed && TallHad.TryGetValue(closed, out var tall))
                {
                    TallHad.Remove(closed);
                    closed.SetCurrentValue(Avalonia.Layout.Layoutable.MaxHeightProperty, (double)tall);
                }
                if (!PartHad.TryGetValue(popup, out var place) || place is not Avalonia.Point had) return;
                PartHad.Remove(popup);
                popup.SetCurrentValue(Avalonia.Controls.Primitives.Popup.HorizontalOffsetProperty, had.X);
                popup.SetCurrentValue(Avalonia.Controls.Primitives.Popup.VerticalOffsetProperty, had.Y);
                return;
            }
            if (popup.Child is not { } child || HostOf(child) is not { } host || (popup.PlacementTarget ?? popup.Parent as Avalonia.Controls.Control) is not { } target) return;
            var menu = child as KillerFamily.Compat.ContextMenu;
            if (menu == null && (HostOf(target) is not { } outer || HostScale(outer) == 1)) return;
            var window = KillerFamily.Compat.ContextMenu.RootOf(target) as Window;
            double scale = Of(window), width = child.Bounds.Width;
            if (scale > 1 && width > 0) scale = Math.Max(1, Math.Min(scale, RoomOf(window).Width / width));
            Avalonia.Thickness halo = child.Margin;
            if (menu != null)
            {
                foreach (var part in Avalonia.VisualTree.VisualExtensions.GetVisualChildren(menu)) { halo = ((Avalonia.Controls.Control)part).Margin; break; }
                if (scale > 1) scale = Math.Max(1, Math.Min(scale, MenuRoom(menu, width, halo)));
            }
            if (scale == 1) return;
            var larger = new Avalonia.Media.ScaleTransform(scale, scale);
            if (host is Avalonia.Controls.Primitives.PopupRoot own) own.Transform = larger;
            else ((Avalonia.Controls.Primitives.OverlayPopupHost)host).Transform = larger;
            if (menu != null && !double.IsInfinity(menu.MaxHeight))
            {
                double around = halo.Top + halo.Bottom;
                TallHad.Add(menu, menu.MaxHeight);
                menu.SetCurrentValue(Avalonia.Layout.Layoutable.MaxHeightProperty, Math.Max(0, menu.MaxHeight - around) / scale + around);
            }
            // A popup made in code, such as a card's drawer, has its place from that code.
            if (popup.Placement == Avalonia.Controls.PlacementMode.Custom || (menu == null && popup.TemplatedParent == null)) return;
            double x = popup.HorizontalOffset, y = popup.VerticalOffset;
            if (menu == null)
            {
                PartHad.Add(popup, new Avalonia.Point(x, y));
                (x, y) = (x * scale, y * scale);
            }
            bool mirrored = target.FlowDirection == Avalonia.Media.FlowDirection.RightToLeft;
            popup.SetCurrentValue(Avalonia.Controls.Primitives.Popup.HorizontalOffsetProperty, x + (mirrored ? halo.Right : -halo.Left) * (scale - 1));
            popup.SetCurrentValue(Avalonia.Controls.Primitives.Popup.VerticalOffsetProperty, y - halo.Top * (scale - 1));
        });

        // The place a submenu has at 100% and how tall a menu may get then, while they are open at another size.
        private static readonly ConditionalWeakTable<Avalonia.Controls.Primitives.Popup, object> PartHad = new();
        private static readonly ConditionalWeakTable<Avalonia.Controls.Control, object> TallHad = new();
#endif
    }
}
