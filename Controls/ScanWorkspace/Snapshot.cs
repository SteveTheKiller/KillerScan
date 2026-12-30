using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using KillerScan.Services;
#if !NET48
using Border = KillerFamily.Compat.DrawnBorder;   // the cards draw themselves, which Avalonia's own Border is sealed against
#endif

namespace KillerScan.Controls
{
    /// <summary>
    /// Snapshots of the topology view. The PNG that already existed is one of four: a flattened
    /// JPEG for pasting somewhere that will not take a transparent image, a PNG with the pane
    /// background left out so the picture can sit on someone else's document, and an HTML file
    /// carrying real SVG, which stays sharp at any size and can be edited afterwards.
    /// </summary>
    public partial class ScanWorkspace
    {
        private enum SnapshotFormat { PngTransparent, Jpeg, Svg }

        private void ExportSnapshotPngAlpha_Click(object sender, RoutedEventArgs e) => Export("png");
        private void ExportSnapshotJpeg_Click(object sender, RoutedEventArgs e) => Export("jpg");
        private void ExportSnapshotSvg_Click(object sender, RoutedEventArgs e) => Export("svg");

        private void ExportSnapshot(SnapshotFormat format)
        {
            if (!_showTopology || TopologyCanvas.Width <= 0 || TopologyCanvas.Height <= 0) return;

            (string filter, string extension) = format switch
            {
                SnapshotFormat.Jpeg => (Loc("Str_Filter_Jpeg") + "|*.jpg", ".jpg"),
                SnapshotFormat.Svg  => (Loc("Str_Filter_Html") + "|*.html", ".html"),
                _                   => (Loc("Str_Filter_Png") + "|*.png", ".png"),
            };

            var dlg = new FileDialog(FileDialogMode.Save)
            {
                Filter = filter,
                FileName = $"KillerScan_Topology_{DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture)}{extension}",
                DefaultExt = extension,
                AddExtension = true
            };
            if (dlg.ShowDialog(Window.GetWindow(this)) != true) return;

            try
            {
                if (format == SnapshotFormat.Svg) ExportFile.WriteText(dlg.FileName, BuildTopologySvg(), new UTF8Encoding(false));
                else WriteTopologyRaster(dlg.FileName, format);
                // System.IO.Path spelled out: System.Windows.Shapes.Path is in scope here too,
                // because this file draws the connectors.
                StatusText.Text = string.Format(Loc("Str_St_Exported"), System.IO.Path.GetFileName(dlg.FileName));
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // Same failure path the other exports use, so a locked file or a full disk reports
                // itself the same way whichever menu entry you picked.
                MessageBox.Show(string.Format(Loc("Str_Err_Export"), ex.Message),
                    AppInfo.DisplayName, MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// Renders the whole canvas, not the part of it on screen, so devices scrolled out of view
        /// are still in the file. The transparent variant simply skips the background rectangle.
        /// </summary>
        private void WriteTopologyRaster(string path, SnapshotFormat format)
        {
            // The laid-out size, not the canvas, which FitTopologyCanvas trims to the zoom on screen.
            int width = Math.Max(1, (int)Math.Ceiling(_topologyLayoutSize.Width));
            int height = Math.Max(1, (int)Math.Ceiling(_topologyLayoutSize.Height));

            var drawing = new DrawingVisual();
            using (DrawingContext dc = drawing.RenderOpen())
            {
                if (format == SnapshotFormat.Jpeg)
                {
                    // JPEG has no alpha, so it is flattened onto the theme's own surface: the pane
                    // brush first, which is a tiling drawing rather than a flat colour on 98SE,
                    // then the film grain over it at the strength that theme uses. Without the
                    // grain the exported picture is visibly smoother than the app it came from.
                    var background = TryFindResource("ScanContentPaneBrush") as Brush ?? Brushes.Black;
                    var area = new Rect(0, 0, width, height);
                    dc.DrawRectangle(background, null, area);

                    if (TryFindResource("GrainTileBrush") is Brush grain)
                    {
                        double opacity = TryFindResource("GrainOpacity") is double value ? value : 0.0;
                        if (opacity > 0)
                        {
                            dc.PushOpacity(opacity);
                            dc.DrawRectangle(grain, null, area);
                            dc.Pop();
                        }
                    }
                }
                dc.DrawRectangle(new VisualBrush(TopologyCanvas)
                {
                    Stretch = Stretch.None,
                    AlignmentX = AlignmentX.Left,
                    AlignmentY = AlignmentY.Top
                }, null, new Rect(0, 0, width, height));
            }

            var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(drawing);

            BitmapEncoder encoder = format == SnapshotFormat.Jpeg
                ? new JpegBitmapEncoder { QualityLevel = 92 }
                : new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            ExportFile.Write(path, encoder.Save);
        }

        /// <summary>
        /// The same picture as vectors rather than pixels, walked off the canvas itself so what is
        /// written is what is on screen, including boxes you moved. Wrapped in a minimal HTML page
        /// so it opens in a browser by double-clicking, with the SVG inline so it can be lifted
        /// straight out into a document or an editor.
        /// </summary>
        private string BuildTopologySvg()
        {
            var ci = CultureInfo.InvariantCulture;
            double width = _topologyLayoutSize.Width, height = _topologyLayoutSize.Height;

            var svg = new StringBuilder();
            svg.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 ")
               .Append(width.ToString("0.##", ci)).Append(' ').Append(height.ToString("0.##", ci))
               .Append("\" width=\"").Append(width.ToString("0.##", ci))
               .Append("\" height=\"").Append(height.ToString("0.##", ci)).Append("\">\n");

            // Connectors first so the boxes sit on top of them, matching the canvas.
            foreach (var line in TopologyCanvas.Children.OfType<Line>())
            {
                svg.Append("  <line x1=\"").Append(line.X1.ToString("0.##", ci))
                   .Append("\" y1=\"").Append(line.Y1.ToString("0.##", ci))
                   .Append("\" x2=\"").Append(line.X2.ToString("0.##", ci))
                   .Append("\" y2=\"").Append(line.Y2.ToString("0.##", ci))
                   .Append("\" stroke=\"").Append(Hex(line.Stroke, "#808080"))
                   .Append("\" stroke-width=\"").Append(line.StrokeThickness.ToString("0.##", ci))
                   .Append("\" stroke-dasharray=\"")
                   .Append(string.Join(" ", (line.StrokeDashArray ?? []).Select(dash => (dash * line.StrokeThickness).ToString("0.##", ci))))
                   .Append("\" opacity=\"")
                   .Append(line.Opacity.ToString("0.##", ci)).Append("\"/>\n");
                // Curved links draw as a solid curve over their hidden straight line (TopologyLinks.cs).
                if (_topologyCurves.TryGetValue(line, out var curve) && curve.Tag is ValueTuple<Point, Point> bend)
                {
                    string P(Point p) => p.X.ToString("0.##", ci) + "," + p.Y.ToString("0.##", ci);
                    svg.Append("  <path d=\"M ").Append(P(new Point(line.X1, line.Y1)))
                       .Append(" C ").Append(P(bend.Item1)).Append(' ').Append(P(bend.Item2)).Append(' ').Append(P(new Point(line.X2, line.Y2)))
                       .Append("\" fill=\"none\" stroke=\"").Append(Hex(curve.Stroke, "#808080"))
                       .Append("\" stroke-width=\"1\" opacity=\"").Append(curve.Opacity.ToString("0.##", ci)).Append("\"/>\n");
                }
            }

            int nodeIndex = 0;
            foreach (var node in TopologyCanvas.Children.OfType<Border>())
            {
                double x = Canvas.GetLeft(node), y = Canvas.GetTop(node);
                if (double.IsNaN(x) || double.IsNaN(y)) continue;
                double w = node.Width, h = node.Height;
                if (double.IsNaN(w) || double.IsNaN(h)) continue;

                string id = "card" + (++nodeIndex).ToString(ci);
                string strip = Hex((node as TopologyNode)?.StripBrush, "#808080");
                svg.Append("  <g>\n");
                if (node is TopologyNode card && card.Piece(w, h) is { } piece)
                {
                    // The same cut card as on screen (TopologyNode): its fill, the sheen, one line all the way round and the
                    // strip along its foot in the type's colour.
                    string Corners(IEnumerable<Point> points) =>
                        string.Join(" ", points.Select(p => (x + p.X).ToString("0.##", ci) + "," + (y + p.Y).ToString("0.##", ci)));
                    void Polygon(IEnumerable<Point> points, string fill, string line = "")
                        => svg.Append("    <polygon points=\"").Append(Corners(points)).Append("\" fill=\"").Append(fill).Append('"').Append(line).Append("/>\n");
                    Polygon(piece, SvgFill(svg, card.Fill, id, y, h, "#101010"));
                    if (!card.Selected) Polygon(piece, SvgFill(svg, TopologyNode.Sheen, id + "s", y, h, "none"));
                    Polygon(CutFace.Inside(piece, 0.5), "none", " stroke=\"" + Hex(card.BorderBrush, "#404040") + "\" stroke-width=\"1\"");
                    Polygon(TopologyNode.Foot(piece), strip);
                }
                else
                {
                    // A square card, whose strip fades out toward both sides. User-space units: the strip is a flat line, whose
                    // zero-height box would leave a box-unit gradient unpainted.
                    const double inset = 0.5;
                    svg.Append("    <defs><linearGradient id=\"").Append(id)
                       .Append("\" gradientUnits=\"userSpaceOnUse\" x1=\"").Append(x.ToString("0.##", ci))
                       .Append("\" y1=\"0\" x2=\"").Append((x + w).ToString("0.##", ci)).Append("\" y2=\"0\">")
                       .Append("<stop offset=\"0\" stop-color=\"").Append(strip).Append("\" stop-opacity=\"0\"/>")
                       .Append("<stop offset=\"0.3\" stop-color=\"").Append(strip).Append("\"/>")
                       .Append("<stop offset=\"0.7\" stop-color=\"").Append(strip).Append("\"/>")
                       .Append("<stop offset=\"1\" stop-color=\"").Append(strip).Append("\" stop-opacity=\"0\"/>")
                       .Append("</linearGradient></defs>\n");
                    svg.Append("    <rect x=\"").Append(x.ToString("0.##", ci))
                       .Append("\" y=\"").Append(y.ToString("0.##", ci))
                       .Append("\" width=\"").Append(w.ToString("0.##", ci))
                       .Append("\" height=\"").Append(h.ToString("0.##", ci))
                       .Append("\" fill=\"").Append(Hex(node.Background, "#101010")).Append("\"/>\n");
                    svg.Append("    <rect x=\"").Append((x + inset).ToString("0.##", ci))
                       .Append("\" y=\"").Append((y + inset).ToString("0.##", ci))
                       .Append("\" width=\"").Append((w - 2 * inset).ToString("0.##", ci))
                       .Append("\" height=\"").Append((h - 2 * inset).ToString("0.##", ci))
                       .Append("\" fill=\"none\" stroke=\"").Append(Hex(node.BorderBrush, "#404040"))
                       .Append("\" stroke-width=\"1\"/>\n");
                    svg.Append("    <line x1=\"").Append(x.ToString("0.##", ci))
                       .Append("\" y1=\"").Append((y + h - 1).ToString("0.##", ci))
                       .Append("\" x2=\"").Append((x + w).ToString("0.##", ci))
                       .Append("\" y2=\"").Append((y + h - 1).ToString("0.##", ci))
                       .Append("\" stroke=\"url(#").Append(id).Append(")\" stroke-width=\"2\"/>\n");
                }

                if (node.Child is StackPanel stack)
                {
                    // The two text lines are the name and the address.
                    double textY = y + node.BorderThickness.Top + node.Padding.Top + 1;
                    foreach (var text in stack.Children.OfType<TextBlock>())
                    {
                        textY += text.Margin.Top + text.FontSize;
                        svg.Append("    <text text-anchor=\"middle\" x=\"").Append((x + w / 2).ToString("0.##", ci))
                           .Append("\" y=\"").Append(textY.ToString("0.##", ci))
                           .Append("\" font-family=\"").Append(Escape(SvgFonts(text.FontFamily?.Source)))
                           .Append("\" font-weight=\"").Append(text.FontWeight == FontWeights.SemiBold ? "600" : "400")
                           .Append("\" font-size=\"").Append(text.FontSize.ToString("0.##", ci))
                           .Append("\" fill=\"").Append(Hex(text.Foreground, "#e0e0e0"))
                           .Append("\" opacity=\"").Append(text.Opacity.ToString("0.##", ci))
                           .Append("\">").Append(Escape(text.Text)).Append("</text>\n");
                        textY += text.ActualHeight - text.FontSize + text.Margin.Bottom;
                    }
                }
                svg.Append("  </g>\n");
            }
            svg.Append("</svg>");

            string pane = Hex(TryFindResource("ScanContentPaneBrush") as Brush, "#101010");
            string title = Escape(_active.ScannedSubnet.Length > 0 ? _active.ScannedSubnet : "KillerScan");
            return "<!doctype html>\n<html lang=\"en\">\n<head>\n<meta charset=\"utf-8\">\n<title>"
                 + title + " topology</title>\n<style>\n"
                 + "  body { margin: 0; background: " + pane + "; display: flex; justify-content: center; }\n"
                 + "  svg { max-width: 100%; height: auto; }\n"
                 + "</style>\n</head>\n<body>\n" + svg + "\n</body>\n</html>\n";
        }

        /// <summary>A list of fonts without the folders the app's own fonts have in front ("./Fonts/#Killer Sans UI"). A browser
        /// reads none of the list when one name in it isn't a plain name.</summary>
        private static string SvgFonts(string? fonts) =>
            string.Join(", ", (fonts ?? "Segoe UI").Split(',').Select(font => font.Substring(font.LastIndexOf('#') + 1).Trim()));

        /// <summary>What fills a card in the SVG: a plain color, or a gradient from its top to its foot, which it writes first.</summary>
        private static string SvgFill(StringBuilder svg, Brush? brush, string id, double top, double height, string fallback)
        {
            if (brush is not LinearGradientBrush gradient || gradient.GradientStops.Count == 0) return Hex(brush, fallback);
            var ci = CultureInfo.InvariantCulture;
            svg.Append("    <defs><linearGradient id=\"").Append(id).Append("\" gradientUnits=\"userSpaceOnUse\" x1=\"0\" y1=\"")
               .Append(top.ToString("0.##", ci)).Append("\" x2=\"0\" y2=\"").Append((top + height).ToString("0.##", ci)).Append("\">");
            foreach (var stop in gradient.GradientStops)
                svg.Append("<stop offset=\"").Append(stop.Offset.ToString("0.##", ci))
                   .Append("\" stop-color=\"").Append($"#{stop.Color.R:X2}{stop.Color.G:X2}{stop.Color.B:X2}")
                   .Append("\" stop-opacity=\"").Append((stop.Color.A / 255.0).ToString("0.##", ci)).Append("\"/>");
            svg.Append("</linearGradient></defs>\n");
            return "url(#" + id + ")";
        }

        /// <summary>A brush as #rrggbb, or the fallback when it stands for no one color. 98SE's white pane does, with
        /// film grain on it too.</summary>
        private static string Hex(Brush? brush, string fallback) =>
            GrainTexture.PlainColor(brush) is Color color ? $"#{color.R:X2}{color.G:X2}{color.B:X2}" : fallback;

        private static string Escape(string? text) => string.IsNullOrEmpty(text)
            ? string.Empty
            : text!.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
    }
}
