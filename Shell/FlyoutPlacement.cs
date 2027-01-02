using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using KillerScan.Shell;

namespace KillerScan.Controls
{
    /// <summary>
    /// Where every flyout opens: in the content pane, against the edge beside the icon rail, at
    /// the height of the rail button that opened it.
    ///
    /// The bottom buttons' menus sit in the pane's corner, eight pixels in from the rail and from
    /// the pane's foot. A menu opened from a button higher up rises with it: its visible bottom
    /// edge lines up with the button's bottom, so a one-item menu sits beside its button instead
    /// of stranded down in the corner. It never drops below the corner and never rises past the
    /// pane's top, except a menu taller than the pane: that one keeps its foot in the corner and
    /// rises as high as it needs, bounded only by the window. With the sidebar on the right the same rule mirrors; on
    /// the top or bottom the menu takes the pane's near right corner, because the strip's rail
    /// buttons sit at its right end (2026-11-25).
    ///
    /// Why the pane and not the button or a built-in mode: a Popup is its own top-level window and
    /// WPF's modes only avoid the SCREEN edge. They do not know the app window, the footer or the
    /// rail exist, so "right of the button" hung over the desktop and "Top" covered the status bar
    /// (2026-07-30). The pane is the one element bounded by all three.
    ///
    /// Placement is computed against an UNSCALED root, not the zoomed pane. With the pane as
    /// PlacementTarget, WPF multiplied a Popup's coordinates by the app size while a ContextMenu
    /// took a different path, so the two kinds of flyout landed in different places at any size
    /// but 100% (KillerScan).
    ///
    /// WIRING (at startup, and again when the sidebar moves to another edge):
    ///     FlyoutPlacement.UsePane(ContentPane, side);           // or UsePane(pane, root, side)
    /// then, each time a flyout opens:
    ///     FlyoutPlacement.Attach(historyMenu, historyButton);   // rises with its button
    ///     FlyoutPlacement.Attach(themeMenu, null);              // large menus: always the corner
    ///     themeMenu.IsOpen = true;
    ///
    /// The big menus (theme, language) always open in the corner whatever button opens them:
    /// raised to a button they would cover the pane they are meant to sit beside.
    ///
    /// The flyout's card carries a transparent margin for its drop shadow (FlyoutCard, or the
    /// ContextMenu template's MenuRoot); that halo is read from the card itself and taken off, so
    /// the VISIBLE card sits the eight pixels in. Do not add an inset of your own.
    ///
    /// UsePane without a side keeps the side (and root) already set, so a picker that re-points
    /// the pane on every open does not move a right-docked rail's menus back to the left.
    ///
    /// A pane that carries a strip along its foot which is not pane (a row of tabs below the
    /// list) says where its visible foot is with SetVisibleFoot. The corner then sits eight pixels
    /// above that strip instead of over it. It is read each time a flyout opens, so it follows
    /// the strip as it comes and goes. An app that never sets it keeps the pane's own foot.
    ///
    /// A strip along the pane's head (a row of document tabs above the card) works the same way
    /// with SetVisibleHead: a top sidebar's menus then sit eight pixels below the card's top
    /// instead of over the tabs (2026-11-26).
    ///
    /// While an autohide rail is out over the pane (RailAutohide), the pane starts at the rail's inner
    /// edge for every rule here, so its menus open where they open beside a rail that stays.
    ///
    /// Fixed placements for menus that are not rail flyouts, measured against the pane itself:
    ///     AttachTopLeft(popup)                  the pane's top-left corner
    ///     AttachTopRight(menu)                  8px in from the pane's top-right (title bar menus)
    ///     AttachBelowRight(menu, button)        under a toolbar button, right edges aligned
    ///     AttachBesideButton(menu, button)      in from the rail, centered on its button
    ///     AttachInsidePane(menu or popup, button, alignRight)
    ///                                           8px inside the pane's top corner, for a flyout
    ///                                           anchored to a button inside the pane
    ///
    /// The room for a card's shadow may reach over the edge of the screen. WPF pushes a popup that does back onto the screen,
    /// card and all, so a menu in a window at the screen's edge stood up to 22 pixels from its place, over the rail. Every
    /// menu placed here is held where its rule has it. An app's own placement gets the same from Hold(menu).
    ///
    /// Right-to-left windows (Arabic, Hebrew, Persian, Urdu) mirror every rule above: left and
    /// right here mean the start and end of the reading direction. A left sidebar's rail sits on
    /// the window's right, so its menus open in the pane beside it, eight pixels in from the
    /// rail; a top strip's buttons sit at its left end, so its menus take the pane's left corner.
    /// WPF anchors a custom placement at a right-to-left target's visual top-right but still adds
    /// the offset to the right, which hung every menu off the window's right edge (2026-12-07).
    /// Each placement is worked out in the target's own mirrored frame and goes through
    /// ScreenX, which turns it into the offset WPF wants.
    /// </summary>
    internal static class FlyoutPlacement
    {
        private const double Inset = 8;
        private static readonly Thickness DefaultCardHalo = new(22, 18, 22, 26);

        // Held weakly: every window points these at itself, and a strong static reference kept the
        // last window that did so alive after it closed (KillerPDF's window collection check).
        private static WeakReference<FrameworkElement>? _paneRef, _rootRef;
        private static FrameworkElement? _pane
        {
            get => _paneRef != null && _paneRef.TryGetTarget(out var pane) ? pane : null;
            set => _paneRef = value == null ? null : new WeakReference<FrameworkElement>(value);
        }
        private static FrameworkElement? _root
        {
            get => _rootRef != null && _rootRef.TryGetTarget(out var root) ? root : null;
            set => _rootRef = value == null ? null : new WeakReference<FrameworkElement>(value);
        }
        private static SidebarSide _side;

        /// <summary>The content pane. Set once at startup; every flyout positions against it.
        /// Without a side the current side is kept (Left until one is given), and the root set
        /// earlier is kept while the pane is the same.</summary>
        internal static void UsePane(FrameworkElement pane, SidebarSide? side = null)
        {
            if (!ReferenceEquals(pane, _pane)) _root = null;
            _pane = pane;
            if (side is { } s) _side = s;
        }

        /// <summary>The content pane and the unscaled element placement is measured in (the
        /// window's root grid). Without a root, the window's content is used. Without a side the
        /// current side is kept.</summary>
        internal static void UsePane(FrameworkElement pane, FrameworkElement? root, SidebarSide? side = null)
        {
            _pane = pane;
            _root = root;
            if (side is { } s) _side = s;
        }

        private static FrameworkElement? Root =>
            _root ?? (_pane == null ? null : Window.GetWindow(_pane)?.Content as FrameworkElement) ?? _pane;

        /// <summary>A placement's x worked out in the target's own frame (the popup's start edge,
        /// measured from the target's start edge along the reading direction), as the offset WPF
        /// adds. A right-to-left target's origin is its visual top-right, and WPF adds the offset
        /// to the right of it without mirroring, so the popup's own width goes back in. An app's
        /// own custom placements use it too.</summary>
        internal static double ScreenX(double x, double popupWidth, DependencyObject? target)
            => target is FrameworkElement { FlowDirection: FlowDirection.RightToLeft } ? -x - popupWidth : x;

        /// <summary>The pane's visible foot: given the root placement measures in, the Y of the
        /// strip's top in that root's DIPs, or NaN while no strip covers the foot. Stored on the
        /// pane itself, so it goes away with the pane's window.</summary>
        internal static readonly DependencyProperty VisibleFootProperty = DependencyProperty.RegisterAttached(
            "VisibleFoot", typeof(Func<FrameworkElement, double>), typeof(FlyoutPlacement), new PropertyMetadata(null));

        internal static void SetVisibleFoot(FrameworkElement pane, Func<FrameworkElement, double>? foot)
            => pane.SetValue(VisibleFootProperty, foot);

        /// <summary>The pane's visible head: the Y of the card's top below a strip along the
        /// pane's head, in the root's DIPs, or NaN while no strip covers the head.</summary>
        internal static readonly DependencyProperty VisibleHeadProperty = DependencyProperty.RegisterAttached(
            "VisibleHead", typeof(Func<FrameworkElement, double>), typeof(FlyoutPlacement), new PropertyMetadata(null));

        internal static void SetVisibleHead(FrameworkElement pane, Func<FrameworkElement, double>? head)
            => pane.SetValue(VisibleHeadProperty, head);

        /// <summary>The icon rail while it is out over the pane (RailAutohide): given the root, the rail's bounds there,
        /// or null while it isn't. Rail flyouts then open beside the rail instead of under it.</summary>
        internal static readonly DependencyProperty RailOverProperty = DependencyProperty.RegisterAttached(
            "RailOver", typeof(Func<FrameworkElement, Rect?>), typeof(FlyoutPlacement), new PropertyMetadata(null));

        internal static void SetRailOver(FrameworkElement pane, Func<FrameworkElement, Rect?>? rail)
            => pane.SetValue(RailOverProperty, rail);

        /// <summary>Whether the flyout placed last is open.</summary>
        internal static bool Showing => _last != null && _last.TryGetTarget(out var flyout)
            && (flyout is Popup { IsOpen: true } || flyout is ContextMenu { IsOpen: true });
        private static WeakReference<FrameworkElement>? _last;

        /// <summary>
        /// A second click on the button closes its menu. The press itself closes an open menu, as a press anywhere
        /// outside does, and WPF then hands that same press to the button, whose click would find the menu closed and
        /// open it again. The button leaves that one press alone, and so does a right click. Call it once, before the
        /// button's own ContextMenuOpening handler is added, since the first one that handles it is the last to see it.
        /// </summary>
        internal static void CloseOnSecondClick(ContextMenu menu, FrameworkElement button)
        {
            Follow(menu, button);
#if NET48 || WINDOWS
            int? closing = null;   // the time stamp of the press that closed the menu
            bool rightClosed = false;
            System.Windows.Input.Mouse.AddPreviewMouseDownOutsideCapturedElementHandler(menu, (_, e) => closing = e.Timestamp);
            button.PreviewMouseLeftButtonDown += (_, e) =>
            {
                if (closing == e.Timestamp) e.Handled = true;
                closing = null;
            };
            // A right click opens the menu on its release, and the menu key has no pointer place (-1).
            button.PreviewMouseRightButtonDown += (_, e) => { rightClosed = closing == e.Timestamp; closing = null; };
            // Some rails open the menu from the release itself, before a menu is asked for.
            button.PreviewMouseRightButtonUp += (_, e) => { if (rightClosed) e.Handled = true; };
            button.ContextMenuOpening += (_, e) =>
            {
                if (rightClosed && e.CursorLeft >= 0) e.Handled = true;
                rightClosed = false;
            };
#else
            // The window closes the menu on its way to handing the press to the button. What is posted meanwhile runs once that press
            // is done with, so only the press that closed the menu finds this set.
            bool closing = false, rightClosed = false;
            menu.Opener = button;
            menu.Closed += (_, _) =>
            {
                closing = true;
                Avalonia.Threading.Dispatcher.UIThread.Post(() => closing = false, Avalonia.Threading.DispatcherPriority.Send);
            };
            button.PreviewMouseLeftButtonDown += (_, e) => { if (closing || menu.IsOpen) e.Handled = true; };
            // The release of a right click asks for the menu, and here the button's own handler would be asked first.
            button.PreviewMouseRightButtonDown += (_, _) => rightClosed = closing || menu.IsOpen;
            button.AddHandler(Avalonia.Input.InputElement.PointerReleasedEvent, (_, e) =>
            {
                if (e.InitialPressMouseButton != Avalonia.Input.MouseButton.Right) return;
                if (rightClosed) e.Handled = true;
                rightClosed = false;
            }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
#endif
        }

        // In a short window a long menu scrolls. It opens with its picked row in sight, which is the RadioButton in it that is checked, and
        // doesn't move where that row is in sight anyway. Escape closes it also while the keyboard is still in the window.
        private static void Follow(ContextMenu menu, FrameworkElement button)
        {
            Window? owner = null;
            void Escape(object sender, KeyEventArgs e)
            {
                if (e.Key != Key.Escape || !menu.IsOpen) return;
                menu.IsOpen = false;
                e.Handled = true;
            }
            menu.Opened += (_, _) =>
            {
                if (owner is not null) owner.PreviewKeyDown -= Escape;
                owner = Window.GetWindow(button);
                if (owner is not null) owner.PreviewKeyDown += Escape;
                Inside<ScrollViewer>(menu, _ => true)?.ScrollToTop();
                menu.Dispatcher.BeginInvoke(new Action(() => Inside<RadioButton>(menu, row => row.IsChecked == true)?.BringIntoView()),
                    System.Windows.Threading.DispatcherPriority.Loaded);
            };
            menu.Closed += (_, _) =>
            {
                if (owner is not null) owner.PreviewKeyDown -= Escape;
                owner = null;
            };
#if !(NET48 || WINDOWS)
            // WPF scrolls to a row the arrow keys reach. Not for a click, which would lose the row under the mouse.
            menu.AddHandler(Avalonia.Input.InputElement.GotFocusEvent, (_, e) =>
            {
                if (e.NavigationMethod != Avalonia.Input.NavigationMethod.Pointer && e.Source is Avalonia.Controls.Control row and not Avalonia.Controls.MenuItem) row.BringIntoView();
            }, handledEventsToo: true);
#endif
        }

        private static T? Inside<T>(DependencyObject under, Func<T, bool> wanted) where T : class
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(under); i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(under, i);
                if (child is T one && wanted(one)) return one;
                if (Inside(child, wanted) is { } deeper) return deeper;
            }
            return null;
        }

        /// <summary>
        /// The same for a right click anywhere on the rail: the card it opened closes on a second one at the same place,
        /// whether the app keeps one card or builds one for each click. The press closes the card, and its release, which
        /// would open it again, is left alone. A right click on another icon still opens what belongs there. Call it once
        /// for each rail, at startup.
        /// </summary>
        internal static void CloseOnSecondRightClick(FrameworkElement rail)
        {
            DependencyObject? pressed = null, opener = null;   // the icon, or the rail itself between them
            bool swallow = false;
#if NET48 || WINDOWS
            WatchMenus();
            int? closing = null;   // the time stamp of the press that closed the card
            rail.PreviewMouseRightButtonDown += (_, e) =>
            {
                pressed = RailSpot(e.OriginalSource as DependencyObject, rail);
                swallow = closing == e.Timestamp && ReferenceEquals(pressed, opener);
                closing = null;
            };
            rail.PreviewMouseRightButtonUp += (_, e) =>
            {
                // A card opens at the pointer, and the press that closes it can land in the room for its shadow, which is the
                // card's own window. The rail then gets the release alone.
                if (closing != null) swallow = ReferenceEquals(RailSpot(e.OriginalSource as DependencyObject, rail), opener);
                closing = null;
                if (swallow) { e.Handled = true; swallow = false; return; }
                Action<ContextMenu> opened = menu =>
                {
                    opener = pressed;
                    void Outside(object sender, System.Windows.Input.MouseButtonEventArgs press) => closing = press.Timestamp;
                    void Closed(object sender, RoutedEventArgs closed)
                    {
                        System.Windows.Input.Mouse.RemovePreviewMouseDownOutsideCapturedElementHandler(menu, Outside);
                        menu.Closed -= Closed;
                    }
                    System.Windows.Input.Mouse.AddPreviewMouseDownOutsideCapturedElementHandler(menu, Outside);
                    menu.Closed += Closed;
                };
                _rightClickOpens = opened;
                rail.Dispatcher.BeginInvoke(new Action(() => { if (_rightClickOpens == opened) _rightClickOpens = null; }),
                    System.Windows.Threading.DispatcherPriority.ContextIdle);
            };
#else
            ContextMenu? card = null;
            bool closing = false;   // set while the press that closed the card is on its way, as in CloseOnSecondClick
            rail.PreviewMouseRightButtonDown += (_, e) =>
            {
                pressed = RailSpot(e.OriginalSource as DependencyObject, rail);
                swallow = (closing || card?.IsOpen == true) && ReferenceEquals(pressed, opener);
                if (swallow && card?.IsOpen == true) card.IsOpen = false;
            };
            rail.AddHandler(Avalonia.Input.InputElement.PointerReleasedEvent, (_, e) =>
            {
                if (e.InitialPressMouseButton != Avalonia.Input.MouseButton.Right) return;
                if (swallow) { e.Handled = true; swallow = false; return; }
                var before = ContextMenu.OpenNow.ToArray();
                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    if (ContextMenu.OpenNow.LastOrDefault() is not { } menu || before.Contains(menu)) return;
                    (card, opener) = (menu, pressed);
                    void Closed(object? sender, Avalonia.Interactivity.RoutedEventArgs closed)
                    {
                        menu.Closed -= Closed;
                        card = null;
                        closing = true;
                        Avalonia.Threading.Dispatcher.UIThread.Post(() => closing = false, Avalonia.Threading.DispatcherPriority.Send);
                    }
                    menu.Closed += Closed;
                });
            }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
#endif
        }

        /// <summary>The icon at this place on the rail, or the rail itself where there is none.</summary>
        private static DependencyObject RailSpot(DependencyObject? at, FrameworkElement rail)
        {
            for (; at != null && !ReferenceEquals(at, rail); at = at is Visual ? VisualTreeHelper.GetParent(at) : LogicalTreeHelper.GetParent(at))
                if (at is ButtonBase || at is FrameworkElement { ContextMenu: not null }) return at;
            return rail;
        }

#if NET48 || WINDOWS
        // The next menu to open is the one the rail's right click asked for.
        private static Action<ContextMenu>? _rightClickOpens;
        private static bool _watchingMenus;

        private static void WatchMenus()
        {
            if (_watchingMenus) return;
            _watchingMenus = true;
            EventManager.RegisterClassHandler(typeof(ContextMenu), ContextMenu.OpenedEvent, new RoutedEventHandler((menu, _) =>
            {
                var opened = _rightClickOpens;
                _rightClickOpens = null;
                opened?.Invoke((ContextMenu)menu);
            }), handledEventsToo: true);
        }
#endif

        private static Rect BesideRail(FrameworkElement pane, FrameworkElement root, Rect bounds)
        {
            if (pane.GetValue(RailOverProperty) is not Func<FrameworkElement, Rect?> over || over(root) is not { } rail) return bounds;
            double left = bounds.Left, top = bounds.Top, right = bounds.Right, bottom = bounds.Bottom;
            switch (_side)
            {
                case SidebarSide.Left: left = Math.Max(left, rail.Right); break;
                case SidebarSide.Right: right = Math.Min(right, rail.Left); break;
                case SidebarSide.Top: top = Math.Max(top, rail.Bottom); break;
                default: bottom = Math.Min(bottom, rail.Top); break;
            }
            return new Rect(left, top, Math.Max(0, right - left), Math.Max(0, bottom - top));
        }

        /// <summary>The pane in the root's DIPs, its foot raised to the visible foot when the pane
        /// gives one. A top sidebar's corner is at the pane's top, so its foot is left alone and
        /// its top drops to the visible head instead.</summary>
        private static Rect PaneIn(FrameworkElement pane, FrameworkElement root)
        {
            Rect bounds = pane.TransformToAncestor(root).TransformBounds(new Rect(pane.RenderSize));
            if (_side == SidebarSide.Top && pane.GetValue(VisibleHeadProperty) is Func<FrameworkElement, double> head)
            {
                double y = head(root);
                if (!double.IsNaN(y) && y > bounds.Top && y < bounds.Bottom)
                {
                    bounds = new Rect(bounds.X, y, bounds.Width, bounds.Bottom - y);
                }
            }
            if (_side != SidebarSide.Top && pane.GetValue(VisibleFootProperty) is Func<FrameworkElement, double> foot)
            {
                double y = foot(root);
                if (!double.IsNaN(y) && y > bounds.Top && y < bounds.Bottom) bounds = new Rect(bounds.X, bounds.Y, bounds.Width, y - bounds.Top);
            }
            return BesideRail(pane, root, bounds);
        }

        /// <summary>Keeps a menu or popup with a placement of its own where that placement has it, also where the room for its
        /// shadow reaches over the edge of the screen. The card itself still stays on the screen.</summary>
        internal static void Hold(FrameworkElement flyout)
        {
#if NET48 || WINDOWS
            if (flyout.GetValue(HeldProperty) is true) return;
            flyout.SetValue(HeldProperty, true);
            // Each opening has a window of its own.
            if (flyout is ContextMenu menu) menu.Opened += (_, _) => HoldWindow(menu);
            else if (flyout is Popup popup) popup.Opened += (_, _) => HoldWindow(popup);
#endif
        }

#if NET48 || WINDOWS
        private static readonly DependencyProperty HeldProperty = DependencyProperty.RegisterAttached(
            "Held", typeof(bool), typeof(FlyoutPlacement), new PropertyMetadata(false));

        private static void HoldWindow(FrameworkElement flyout)
        {
            Visual? shown = flyout is Popup popup ? popup.Child : flyout;
            if (shown == null || PresentationSource.FromVisual(shown) is not System.Windows.Interop.HwndSource source) return;
            source.AddHook((IntPtr window, int message, IntPtr _, IntPtr details, ref bool _) =>
            {
                if (message != WindowPosChanging) return IntPtr.Zero;
                var change = System.Runtime.InteropServices.Marshal.PtrToStructure<WindowPos>(details);
                if ((change.Flags & NoMove) != 0 || PlaceOnScreen(flyout, source) is not { } place) return IntPtr.Zero;
                change.X = (int)Math.Round(place.X);
                change.Y = (int)Math.Round(place.Y);
                System.Runtime.InteropServices.Marshal.StructureToPtr(change, details, false);
                return IntPtr.Zero;
            });
            // It is there already, so it goes to its place now. The fade has not begun to show it. One without a place of its own stays.
            if (PlaceOnScreen(flyout, source) is { } place)
                SetWindowPos(source.Handle, IntPtr.Zero, (int)Math.Round(place.X), (int)Math.Round(place.Y), 0, 0, NoSize | NoZOrder | NoActivate);
        }

        /// <summary>Where a flyout's own rule has its window, in the screen's pixels, with its card kept on the screen.</summary>
        private static Point? PlaceOnScreen(FrameworkElement flyout, System.Windows.Interop.HwndSource source)
        {
            var menu = flyout as ContextMenu;
            var popup = flyout as Popup;
            if ((menu?.Placement ?? popup?.Placement) != PlacementMode.Custom) return null;
            if ((menu?.CustomPopupPlacementCallback ?? popup?.CustomPopupPlacementCallback) is not { } rule) return null;
            if ((menu?.PlacementTarget ?? popup?.PlacementTarget) is not FrameworkElement target || PresentationSource.FromVisual(target) == null) return null;
            if ((menu ?? popup?.Child as FrameworkElement) is not { } shown || source.RootVisual is not FrameworkElement root || source.CompositionTarget is not { } drawn) return null;
            if (!shown.IsDescendantOf(root)) return null;

            Rect Inside(FrameworkElement part, Rect of) => Rect.Transform(part.TransformToAncestor(root).TransformBounds(of), drawn.TransformToDevice);
            Rect Device(FrameworkElement part) => Inside(part, new Rect(part.RenderSize));
            Point origin = target.PointToScreen(new Point());
            Point end = target.PointToScreen(new Point(target.RenderSize.Width, target.RenderSize.Height));
            var size = new Size(Math.Abs(end.X - origin.X), Math.Abs(end.Y - origin.Y));
            var places = rule(Device(shown).Size, size, new Point());
            if (places is not { Length: 1 }) return null;   // with more than one WPF chooses
            Point place = origin + (Vector)places[0].Point;

            var on = new ScreenRect { Left = (int)Math.Min(origin.X, end.X), Top = (int)Math.Min(origin.Y, end.Y), Right = (int)Math.Max(origin.X, end.X), Bottom = (int)Math.Max(origin.Y, end.Y) };
            var info = new ScreenInfo { Size = System.Runtime.InteropServices.Marshal.SizeOf<ScreenInfo>() };
            if (!GetMonitorInfo(MonitorFromRect(ref on, NearestScreen), ref info)) return place;
            ScreenRect screen = menu != null ? info.Work : info.Whole;   // as WPF has it: a menu stays clear of the taskbar
            // The card. A menu with a template of the app's own doesn't name it, and there the placement takes the family's halo off too.
            Thickness halo = DefaultCardHalo;
            Rect face = menu == null ? Device(shown)
                : menu.Template?.FindName("MenuRoot", menu) is FrameworkElement card ? Device(card)
                : Inside(menu, new Rect(halo.Left, halo.Top, Math.Max(0, menu.RenderSize.Width - halo.Left - halo.Right), Math.Max(0, menu.RenderSize.Height - halo.Top - halo.Bottom)));
            return new Point(
                Math.Max(screen.Left - face.Left, Math.Min(place.X, screen.Right - face.Right)),
                Math.Max(screen.Top - face.Top, Math.Min(place.Y, screen.Bottom - face.Bottom)));
        }

        private const int WindowPosChanging = 0x46;
        private const uint NoSize = 1, NoMove = 2, NoZOrder = 4, NoActivate = 16, NearestScreen = 2;
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct WindowPos { public IntPtr Window, After; public int X, Y, Width, Height; public uint Flags; }
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct ScreenRect { public int Left, Top, Right, Bottom; }
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct ScreenInfo { public int Size; public ScreenRect Whole, Work; public uint Flags; }
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr MonitorFromRect(ref ScreenRect rect, uint flags);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool GetMonitorInfo(IntPtr monitor, ref ScreenInfo info);
#endif

        internal static void Attach(Popup popup, UIElement? anchor)
        {
            Hold(popup);
            _last = new WeakReference<FrameworkElement>(popup);
            popup.PlacementTarget = Root;
            popup.Placement = PlacementMode.Custom;
            popup.HorizontalOffset = popup.VerticalOffset = 0;
            Thickness halo = popup.Child is FrameworkElement card ? card.Margin : DefaultCardHalo;
            popup.CustomPopupPlacementCallback = (popupSize, _, _) => Place(popup, popupSize, halo, anchor);
        }

        internal static void Attach(ContextMenu menu, UIElement? anchor)
        {
            Hold(menu);
            _last = new WeakReference<FrameworkElement>(menu);
            menu.PlacementTarget = Root;
            menu.Placement = PlacementMode.Custom;
            menu.HorizontalOffset = menu.VerticalOffset = 0;
            menu.ApplyTemplate();
            Thickness halo = menu.Template?.FindName("MenuRoot", menu) is FrameworkElement card ? card.Margin : DefaultCardHalo;
            FitWindow(menu, halo);
            menu.CustomPopupPlacementCallback = (popupSize, _, _) => Place(menu, popupSize, halo, anchor);
        }

        /// <summary>
        /// Only a window too short for the whole menu makes it scroll. The menu's room runs from
        /// eight pixels inside the window's top down to the pane's corner, eight pixels above the
        /// pane's foot, so its foot stays in the corner; the template's ScrollViewer scrolls the
        /// rest. The pane's top never limits it, since a tall menu rises above the pane.
        /// Measured in the unscaled root's DIPs, the units the menu itself lays out in.
        /// </summary>
        private static void FitWindow(ContextMenu menu, Thickness halo)
        {
            var root = Root;
            if (root == null || root.ActualHeight <= 0)
            {
                menu.ClearValue(FrameworkElement.MaxHeightProperty);
                menu.ClearValue(FrameworkElement.MaxWidthProperty);
                return;
            }
            menu.MaxWidth = Math.Max(0, root.ActualWidth - 2 * Inset) + halo.Left + halo.Right;
            // The language menu counts its columns from the pane's width, and no menu grows wider with the app size, so that they stay
            // beside the rail (LanguageColumns.cs, DialogScale.cs).
            var beside = KillerFamily.Windowing.DialogScale.PaneRoomProperty;
            if (_pane != null && _pane.IsDescendantOf(root) && _pane.ActualWidth > 0) menu.SetValue(beside, Math.Max(0, PaneIn(_pane, root).Width - 2 * Inset));
            else menu.ClearValue(beside);
            double foot = root.ActualHeight;
            if (_side != SidebarSide.Top && _pane != null && _pane.IsDescendantOf(root) && _pane.ActualHeight > 0)
                foot = Math.Min(foot, PaneIn(_pane, root).Bottom);
            menu.MaxHeight = Math.Max(0, foot - 2 * Inset) + halo.Top + halo.Bottom;
        }

        /// <summary>
        /// The callback's sizes are device pixels, so every DIP length is scaled by the root's own
        /// device ratio before it is combined with them.
        /// </summary>
        private static CustomPopupPlacement[] Place(FrameworkElement flyout, Size popupSize, Thickness halo, UIElement? anchor)
        {
            var root = Root;
            if (_pane == null || root == null || !_pane.IsDescendantOf(root))
                return [new CustomPopupPlacement(new Point(0, 0), PopupPrimaryAxis.None)];

            var dpi = VisualTreeHelper.GetDpi(root);
            double sx = dpi.DpiScaleX, sy = dpi.DpiScaleY;
            Rect pane = PaneIn(_pane, root);
            Point Device(Point p) => new(p.X * sx, p.Y * sy);
            var topLeft = Device(pane.TopLeft);
            var bottomRight = Device(pane.BottomRight);
            double inX = Inset * sx, inY = Inset * sy;
            // The halo is in the flyout's own DIPs; the flyout can be scaled differently from the
            // root (app size), so measure its own ratio from the size WPF reports.
            double fx = flyout.ActualWidth > 0 ? popupSize.Width / flyout.ActualWidth : sx;
            double fy = flyout.ActualHeight > 0 ? popupSize.Height / flyout.ActualHeight : sy;

            // A top or bottom strip keeps its rail buttons at its right end, so its menus take
            // the pane's right corner, under or over the buttons that open them.
            double x = _side == SidebarSide.Left
                ? topLeft.X + inX - halo.Left * fx
                : bottomRight.X - popupSize.Width + halo.Right * fx - inX;
            // One wider than the pane goes on over the rail instead of out of the window.
            double wide = Device(new Point(root.ActualWidth, 0)).X;
            x = Math.Max(inX - halo.Left * fx, Math.Min(x, wide - inX - popupSize.Width + halo.Right * fx));

            // The corner: visible card's foot eight pixels above the pane's foot (or its top below
            // the pane's top for a top sidebar).
            double cornerY = _side == SidebarSide.Top
                ? topLeft.Y + inY - halo.Top * fy
                : bottomRight.Y - popupSize.Height + halo.Bottom * fy - inY;
            double y = cornerY;

            // Beside a left or right rail, rise with the button: the visible card's foot level with
            // the button's foot, never below the corner and never above the pane's top.
            if (anchor is FrameworkElement button && button.IsDescendantOf(root) && _side is SidebarSide.Left or SidebarSide.Right)
            {
                double buttonFoot = Device(button.TransformToAncestor(root).Transform(new Point(0, button.RenderSize.Height))).Y;
                double level = buttonFoot - popupSize.Height + halo.Bottom * fy;
                double highest = topLeft.Y + inY - halo.Top * fy;
                y = System.Math.Max(highest, System.Math.Min(cornerY, level));
            }
            // A flyout taller than the pane keeps its foot in the corner and rises above the pane as
            // far as it needs. Only the window bounds it: never below the corner, and never above
            // eight pixels inside the window's top (2026-11-21: pinning it to the pane's top ran
            // the theme menu off the window's bottom, and holding it to the pane cut it off).
            if (_side != SidebarSide.Top)
            {
                var rootSize = Device(new Point(root.ActualWidth, root.ActualHeight));
                double windowTop = inY - halo.Top * fy;
                double windowFoot = rootSize.Y - inY - popupSize.Height + halo.Bottom * fy;
                y = System.Math.Max(windowTop, System.Math.Min(y, System.Math.Min(cornerY, windowFoot)));
            }
            return [new CustomPopupPlacement(new Point(ScreenX(x, popupSize.Width, root), y), PopupPrimaryAxis.None)];
        }

        // The FlyoutCard halo for the fixed placements below, which measure against the pane. It is as large as the menu is drawn.
        private static Thickness FlyoutCardHalo(ContextMenu menu)
        {
            Thickness halo = new Border { Style = Application.Current?.TryFindResource("FlyoutCard") as Style }.Margin;
#if NET48 || WINDOWS
            double scale = menu.LayoutTransform is ScaleTransform drawn ? drawn.ScaleX : 1;
#else
            double scale = Avalonia.Controls.TopLevel.GetTopLevel(menu) is PopupRoot { Transform: ScaleTransform drawn } ? drawn.ScaleX : 1;
#endif
            return new Thickness(halo.Left * scale, halo.Top * scale, halo.Right * scale, halo.Bottom * scale);
        }

        /// <summary>The pane's top-left corner, with no inset (Killendar's export scope popup).</summary>
        internal static void AttachTopLeft(Popup popup)
        {
            Hold(popup);
            popup.PlacementTarget = _pane;
            popup.Placement = PlacementMode.Custom;
            popup.CustomPopupPlacementCallback =
                (popupSize, _, _) => [new CustomPopupPlacement(new Point(ScreenX(0, popupSize.Width, popup.PlacementTarget), 0), PopupPrimaryAxis.None)];
        }

        /// <summary>The title bar's menus (a lock button) open in the pane's top-right corner, 8px
        /// in from the top and the right: the mirror of the rail flyouts' bottom corner.</summary>
        internal static void AttachTopRight(ContextMenu menu)
        {
            Hold(menu);
            menu.PlacementTarget = _pane;
            menu.Placement = PlacementMode.Custom;
            menu.HorizontalOffset = 0;
            menu.VerticalOffset = 0;
            menu.CustomPopupPlacementCallback = (popupSize, targetSize, _) =>
            {
                var halo = FlyoutCardHalo(menu);
                return [new CustomPopupPlacement(new Point(
                    ScreenX(targetSize.Width - popupSize.Width + halo.Right - Inset, popupSize.Width, menu.PlacementTarget),
                    Inset - halo.Top), PopupPrimaryAxis.None)];
            };
        }

        /// <summary>A toolbar dropdown: under its button, the visible card's right edge on the
        /// button's right edge, 4px below it.</summary>
        internal static void AttachBelowRight(ContextMenu menu, FrameworkElement button)
        {
            Hold(menu);
            menu.PlacementTarget = button;
            menu.Placement = PlacementMode.Custom;
            menu.HorizontalOffset = 0;
            menu.VerticalOffset = 0;
            menu.CustomPopupPlacementCallback = (popupSize, targetSize, _) =>
            {
                var halo = FlyoutCardHalo(menu);
                double x = targetSize.Width - popupSize.Width + halo.Right;
                double y = targetSize.Height - halo.Top + 4;
                return [new CustomPopupPlacement(new Point(ScreenX(x, popupSize.Width, button), y), PopupPrimaryAxis.None)];
            };
        }

        /// <summary>In from the rail like the corner menus, but centered on its button vertically
        /// and kept inside the pane (KillerNotes' dictation menu).</summary>
        internal static void AttachBesideButton(ContextMenu menu, FrameworkElement button)
        {
            var pane = _pane;
            if (pane is null) { Attach(menu, button); return; }
            Hold(menu);
            _last = new WeakReference<FrameworkElement>(menu);
            menu.PlacementTarget = pane;
            menu.Placement = PlacementMode.Custom;
            menu.HorizontalOffset = 0;
            menu.VerticalOffset = 0;
            menu.CustomPopupPlacementCallback = (popupSize, targetSize, _) =>
            {
                var halo = FlyoutCardHalo(menu);
                var beside = BesideRail(pane, pane, new Rect(pane.RenderSize));
                double scaleX = pane.ActualWidth > 0 ? targetSize.Width / pane.ActualWidth : 1;
                double x = _side != SidebarSide.Left
                    ? beside.Right * scaleX - popupSize.Width + halo.Right - Inset
                    : beside.Left * scaleX + Inset - halo.Left;
                // Popup target sizes include the app's layout scale. TranslatePoint returns
                // pane-local coordinates, so its height is converted to the callback's units.
                double scaleY = pane.ActualHeight > 0 ? targetSize.Height / pane.ActualHeight : 1;
                double center = button.TranslatePoint(new Point(0, button.ActualHeight / 2), pane).Y * scaleY;
                double visibleHeight = popupSize.Height - halo.Top - halo.Bottom;
                double y = center - visibleHeight / 2 - halo.Top;
                double top = Inset - halo.Top;
                double bottom = targetSize.Height - popupSize.Height + halo.Bottom - Inset;
                return [new CustomPopupPlacement(new Point(ScreenX(x, popupSize.Width, pane), Math.Max(top, Math.Min(bottom, y))), PopupPrimaryAxis.None)];
            };
        }

        /// <summary>A flyout anchored to a button inside the pane: the visible card 8px inside the
        /// pane's top-left corner, or its top-right with <paramref name="alignRight"/>.</summary>
        internal static void AttachInsidePane(ContextMenu menu, UIElement button, bool alignRight = false)
        {
            Hold(menu);
            menu.PlacementTarget = button;
            menu.Placement = PlacementMode.Custom;
            menu.HorizontalOffset = menu.VerticalOffset = 0;
            menu.CustomPopupPlacementCallback = PanePlacement(button, alignRight,
                () => menu.Template?.FindName("MenuRoot", menu) as FrameworkElement);
        }

        /// <inheritdoc cref="AttachInsidePane(ContextMenu, UIElement, bool)"/>
        internal static void AttachInsidePane(Popup popup, UIElement button, bool alignRight = false)
        {
            Hold(popup);
            popup.PlacementTarget = button;
            popup.Placement = PlacementMode.Custom;
            popup.HorizontalOffset = popup.VerticalOffset = 0;
            popup.CustomPopupPlacementCallback = PanePlacement(button, alignRight,
                () => popup.Child as FrameworkElement);
        }

        private static CustomPopupPlacementCallback PanePlacement(UIElement button, bool alignRight, Func<FrameworkElement?> card)
            => (popupSize, targetSize, offset) =>
            {
                if (_pane == null || button is not FrameworkElement element)
                    return [new CustomPopupPlacement(new Point(0, targetSize.Height + 8), PopupPrimaryAxis.None)];
                FrameworkElement? face = card();
                // The card's visible left edge and top, measured from the popup's own visual
                // top-left, in device pixels. Screen points are visual, so a mirrored card or popup
                // reads the same as an unmirrored one.
                Vector faceOffset = new();
                double faceWidth = popupSize.Width;
                if (face != null && PresentationSource.FromVisual(face)?.RootVisual is FrameworkElement popupRoot)
                {
                    Point a = face.PointToScreen(new Point()), b = face.PointToScreen(new Point(face.ActualWidth, 0));
                    Point c = popupRoot.PointToScreen(new Point()), d = popupRoot.PointToScreen(new Point(popupRoot.ActualWidth, 0));
                    faceOffset = new Vector(Math.Min(a.X, b.X) - Math.Min(c.X, d.X), a.Y - c.Y);
                    faceWidth = Math.Abs(b.X - a.X);
                }
                // The pane's start corner is its visual right in a right-to-left window, so the card
                // hangs leftward from that point; its end corner is then the visual left.
                bool cardEndsAtPoint = alignRight != (_pane.FlowDirection == FlowDirection.RightToLeft);
                Point desired = _pane.PointToScreen(new Point(alignRight ? _pane.ActualWidth - Inset : Inset, Inset));
                Point origin = element.PointToScreen(new Point());
                Vector position = desired - origin - faceOffset;
                if (cardEndsAtPoint) position -= new Vector(faceWidth, 0);
                return [new CustomPopupPlacement((Point)position, PopupPrimaryAxis.None)];
            };
    }
}
