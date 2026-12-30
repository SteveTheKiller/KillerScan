using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace KillerScan.Controls
{
    public partial class ScanWorkspace
    {
        private double _topologyZoom = 1;
        internal double TopologyZoom => _topologyZoom;
        /// <summary>The zoom steps the topology card's Zoom tile lists, the current one checked.</summary>
        private List<object> TopologyZoomRows()
        {
            var rows = new List<object>();
            foreach (double zoom in new[] { 0.25, 0.5, 0.75, 1, 1.5, 2, 3 })
            {
                var item = new MenuItem { Header = zoom.ToString("P0"), Tag = zoom, IsCheckable = true, Icon = MenuGlyph.Create(0xE71E),
                    IsChecked = Math.Abs(zoom - _topologyZoom) < 0.0001 };
                item.Click += (_, _) => SetTopologyZoom(zoom,
                    new Point(TopologyScrollViewer.ViewportWidth / 2, TopologyScrollViewer.ViewportHeight / 2));
                rows.Add(item);
            }
            return rows;
        }

        private void UpdateTopologyZoomMenu() => UpdateTopologySettingsUi();

        private void TopologyScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            var presenter = TopologyScrollViewer.Template?.FindName("PART_ScrollContentPresenter", TopologyScrollViewer) as UIElement;
            e.Handled = HandleTopologyWheel(e.Delta, CurrentModifiers, e.GetPosition(presenter ?? TopologyScrollViewer));
        }

        private bool HandleTopologyWheel(int delta, ModifierKeys modifiers, Point pointer)
        {
            if ((modifiers & ModifierKeys.Control) == 0) return false;
            SetTopologyZoom(TopologyGeometry.WheelZoom(_topologyZoom, delta), pointer);
            return true;
        }

        /// <summary>True once the map was zoomed or panned by hand; until then it opens at 100%, centred.</summary>
        private bool _topologyViewSet;
        /// <summary>True when the opened map's cards all fit the pane at 100%, so it has nothing to scroll to.</summary>
        private bool _topologyFits;
        private bool _topologyPanning;
        private Point _topologyPanStart;
        private Point _topologyPanView;

        /// <summary>
        /// Opens the map at 100% with its cards centred in the pane, never zoomed or small in
        /// the top-left corner. A map too big for the pane starts at its top or
        /// left edge on that side and scrolls. Runs on opening the view, on every rebuild until the map is zoomed
        /// or panned by hand, and from the card's Reset.
        /// </summary>
        private void FitTopologyToView()
        {
            if (TopologyCanvas == null || TopologyPane == null) return;
            double viewWidth = TopologyPane.ActualWidth, viewHeight = TopologyPane.ActualHeight;
            if (viewWidth < 2 || viewHeight < 2) return;  // not laid out yet; the pane's SizeChanged rebuild fits it
            Rect bounds = Rect.Empty;
            foreach (var card in TopologyCanvas.Children.OfType<TopologyNode>())
            {
                double left = Canvas.GetLeft(card), top = Canvas.GetTop(card);
                if (double.IsNaN(left) || double.IsNaN(top)) continue;
                bounds = Rect.Union(bounds, new Rect(left, top, card.Width, card.Height));
            }
            if (bounds.IsEmpty) return;
            double margin = 22 * TopologyScale;
            bool fitsWidth = bounds.Width + 2 * margin <= viewWidth, fitsHeight = bounds.Height + 2 * margin <= viewHeight;
            _topologyFits = fitsWidth && fitsHeight;
            _topologyZoom = 1;
            TopologyZoomHost.LayoutTransform = new ScaleTransform(1, 1);
            TopologyPanShift.X = TopologyPanShift.Y = 0;
            FitTopologyCanvas();
            TopologyScrollViewer.UpdateLayout();
            var view = new Point(fitsWidth ? bounds.X + bounds.Width / 2 - viewWidth / 2 : bounds.X - margin,
                fitsHeight ? bounds.Y + bounds.Height / 2 - viewHeight / 2 : bounds.Y - margin);
            if (_topologyFits)
            {
                // Nothing to scroll to, so the shift alone centres it; a scroll range left from before the
                // canvas was trimmed would otherwise take part of the move and then collapse.
                TopologyScrollViewer.ScrollToHorizontalOffset(0);
                TopologyScrollViewer.ScrollToVerticalOffset(0);
                // The zoom host's Grid centres the trimmed canvas in the pane, so that offset comes off too.
                TopologyScrollViewer.UpdateLayout();
                Point inset = TopologyCanvas.TranslatePoint(new Point(), TopologyZoomHost);
                TopologyPanShift.X = -view.X - inset.X;
                TopologyPanShift.Y = -view.Y - inset.Y;
            }
            else SetTopologyView(view, clamp: false);
            UpdateTopologyZoomMenu();
        }

        /// <summary>Where the pane looks onto the zoomed map, in screen pixels: the scroll offset less the pan shift.</summary>
        private Point TopologyView => new(TopologyScrollViewer.HorizontalOffset - TopologyPanShift.X,
            TopologyScrollViewer.VerticalOffset - TopologyPanShift.Y);

        /// <summary>
        /// Points the pane at a spot on the map. The scrollbars take what they can; the rest goes into the pan
        /// shift, so the map follows the cursor even where there is nothing left to scroll to. A pan keeps part
        /// of the map in the pane, so it can never be dragged out of sight.
        /// </summary>
        private void SetTopologyView(Point view, bool clamp)
        {
            double maxX = TopologyScrollViewer.ScrollableWidth, maxY = TopologyScrollViewer.ScrollableHeight;
            if (clamp)
            {
                double keepX = Math.Max(0, TopologyScrollViewer.ViewportWidth - 80), keepY = Math.Max(0, TopologyScrollViewer.ViewportHeight - 80);
                view = new Point(Math.Max(-keepX, Math.Min(maxX + keepX, view.X)), Math.Max(-keepY, Math.Min(maxY + keepY, view.Y)));
            }
            double x = Math.Max(0, Math.Min(maxX, view.X)), y = Math.Max(0, Math.Min(maxY, view.Y));
            TopologyPanShift.X = x - view.X;
            TopologyPanShift.Y = y - view.Y;
            TopologyScrollViewer.ScrollToHorizontalOffset(x);
            TopologyScrollViewer.ScrollToVerticalOffset(y);
        }

        /// <summary>A press on the map's background, or the pane past it, drags the whole map. Cards keep
        /// their own drag, and the scrollbars keep theirs.</summary>
        private void InitTopologyPan()
        {
            TopologyScrollViewer.AddHandler(MouseLeftButtonDownEvent, new MouseButtonEventHandler(TopologyPan_Down), true);
            TopologyScrollViewer.AddHandler(MouseLeftButtonUpEvent, new MouseButtonEventHandler(TopologyPan_Up), true);
            TopologyScrollViewer.MouseMove += TopologyPan_Move;
            TopologyScrollViewer.LostMouseCapture += (_, _) => EndTopologyPan();
        }

        private void TopologyPan_Down(object sender, MouseButtonEventArgs e)
        {
            for (var hit = e.OriginalSource as DependencyObject; hit != null && hit != TopologyScrollViewer;
                 hit = hit is Visual ? VisualTreeHelper.GetParent(hit) : LogicalTreeHelper.GetParent(hit))
                if (hit is TopologyNode or ScrollBar) return;
            _topologyPanStart = PanPointer(e);
            _topologyPanView = TopologyView;
            TopologyCanvas.Focus();
            // Capture keeps the pan going when the pointer leaves the pane; the press and release end it either way.
            TopologyScrollViewer.CaptureMouse();
            _topologyPanning = true;
            DragCursors.BeginDrag();
            e.Handled = true;
        }

        /// <summary>Lets tests move the pointer over the map without a physical mouse, in the map pane's coordinates.</summary>
        internal static Point? PointerOverride { get; set; }
        private Point PanPointer(MouseEventArgs e) => PointerOverride ?? e.GetPosition(TopologyScrollViewer);

        private void TopologyPan_Move(object sender, MouseEventArgs e)
        {
            if (!_topologyPanning) return;
            // Released somewhere the pane never heard about: the pan is over.
            if (PointerOverride == null && e.LeftButton != MouseButtonState.Pressed) { EndTopologyPan(); return; }
            Vector moved = PanPointer(e) - _topologyPanStart;
            if (moved.Length < 1) return;
            _topologyViewSet = true;
            SetTopologyView(new Point(_topologyPanView.X - moved.X, _topologyPanView.Y - moved.Y), clamp: true);
            e.Handled = true;
        }

        private void TopologyPan_Up(object sender, MouseButtonEventArgs e)
        {
            if (!_topologyPanning) return;
            EndTopologyPan();
            TopologyScrollViewer.ReleaseMouseCapture();
            e.Handled = true;
        }

        private void EndTopologyPan()
        {
            if (!_topologyPanning) return;
            _topologyPanning = false;
            DragCursors.EndDrag();
        }

        private void SetTopologyZoom(double zoom, Point pointer)
        {
            zoom = Math.Max(TopologyGeometry.MinimumZoom, Math.Min(TopologyGeometry.MaximumZoom, zoom));
            _topologyViewSet = true;
            if (Math.Abs(zoom - _topologyZoom) < 0.000001) return;
            double x = TopologyGeometry.AnchoredOffset(TopologyScrollViewer.HorizontalOffset, pointer.X, _topologyZoom, zoom);
            double y = TopologyGeometry.AnchoredOffset(TopologyScrollViewer.VerticalOffset, pointer.Y, _topologyZoom, zoom);
            // The pan shift is in screen pixels, so it grows and shrinks with the map to keep the point under the pointer.
            TopologyPanShift.X *= zoom / _topologyZoom;
            TopologyPanShift.Y *= zoom / _topologyZoom;
            _topologyZoom = zoom;
            TopologyZoomHost.LayoutTransform = new ScaleTransform(zoom, zoom);
            // The frame of the card with the keyboard keeps its thickness on screen.
            if (Keyboard.FocusedElement is TopologyNode card) card.InvalidateVisual();
            FitTopologyCanvas();
            TopologyScrollViewer.UpdateLayout();
            // WPF clamps offsets at the canvas edges, where exact anchoring is impossible.
            TopologyScrollViewer.ScrollToHorizontalOffset(x);
            TopologyScrollViewer.ScrollToVerticalOffset(y);
            TopologyScrollViewer.UpdateLayout();
            UpdateTopologyZoomMenu();
        }
    }
}
