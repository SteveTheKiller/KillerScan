using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KillerScan.Controls;

namespace KillerScan.Services
{
    /// <summary>
    /// Trash Polka's window background ink for HTML reports, as two PNG data URIs: the ink with the accent marks taken
    /// out, and the accent's coverage as an alpha mask. The report lays the coverage over the ink filled with its own
    /// --accent, which is the same layer math TrashPolkaRaster uses in the app (Rest/(1 - M) under M tinted in the accent),
    /// so the report shows the app's piece in whatever accent it has. Built once per process at a fixed size on its own
    /// STA thread, so the command line can build it too; a failed build leaves the report without the ink.
    /// Exposure's film is one JPEG on the theme's own background: a report has it in rust, the theme's first color, so nothing in it is recolored.
    /// </summary>
    internal static class ReportWallpaper
    {
        /// <summary>The piece's size in CSS pixels; the report covers the window with it.</summary>
        internal const int Width = 1920, Height = 1080;

        internal sealed class Layers(string ink, string coverage)
        {
            internal string InkUri { get; } = ink;
            internal string CoverageUri { get; } = coverage;
        }

        private static readonly Lazy<Layers?> Built = new(() => OnStaThread(Build), LazyThreadSafetyMode.ExecutionAndPublication);
        private static readonly Lazy<string?> BuiltFilm = new(() => OnStaThread(BuildFilm), LazyThreadSafetyMode.ExecutionAndPublication);

        internal static Layers? Get() => Built.Value;

        /// <summary>Exposure's film as a JPEG data URI.</summary>
        internal static string? GetFilm() => BuiltFilm.Value;

        /// <summary>Readies the drawing the ink needs, where a program without a window has none yet: the command line on Linux.</summary>
        internal static Action? StartDrawing { get; set; }

        private static int _warming;

        /// <summary>Starts the builds in the background, so the first report rarely waits for them. Safe to call often.</summary>
        internal static void Prewarm()
        {
            if (BuiltFilm.IsValueCreated || Interlocked.Exchange(ref _warming, 1) == 1) return;
            System.Threading.Tasks.Task.Run(() => { _ = Built.Value; _ = BuiltFilm.Value; });
        }

        private static T? OnStaThread<T>(Func<T> build) where T : class
        {
            T? result = null;
            var thread = new Thread(() =>
            {
                try { StartDrawing?.Invoke(); result = build(); }
                catch (Exception) { result = null; }
            });
#if NET48
            thread.SetApartmentState(ApartmentState.STA);
#endif
            thread.IsBackground = true;
            thread.Start();
            return thread.Join(TimeSpan.FromSeconds(60)) ? result : null;
        }

        private static Layers Build()
        {
            const int w = Width, h = Height;
            var target = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            Render(target, Colors.Black);
            var ink = new byte[w * h * 4];
            target.CopyPixels(ink, w * 4, 0);
            target.Clear();
            Render(target, Colors.White);
            var light = new byte[w * h * 4];
            target.CopyPixels(light, w * 4, 0);

            // M is the accent's coverage (white render minus black render); the ink keeps Rest/(1 - M), then goes to
            // straight alpha because PNG is not premultiplied.
            var mask = new byte[w * h * 4];
            for (int i = 0; i < ink.Length; i += 4)
            {
                int m = light[i + 1] - ink[i + 1];
                if (m < 0) m = 0;
                if (m > 255) m = 255;
                mask[i + 3] = Step(m, 8);
                if (m == 255) { ink[i] = ink[i + 1] = ink[i + 2] = ink[i + 3] = 0; continue; }
                double k = 255.0 / (255 - m);
                int alpha = (int)Math.Round((ink[i + 3] - m) * k);
                if (alpha <= 0) { ink[i] = ink[i + 1] = ink[i + 2] = ink[i + 3] = 0; continue; }
                if (alpha > 255) alpha = 255;
                for (int c = 0; c < 3; c++)
                {
                    int premultiplied = Math.Min(alpha, (int)Math.Round(ink[i + c] * k));
                    ink[i + c] = Step(Math.Min(255, (int)Math.Round(premultiplied * 255.0 / alpha)), 16);
                }
                ink[i + 3] = Step(alpha, 8);
            }
            return new Layers(Png(ink, w, h), Png(mask, w, h));
        }

        private static string BuildFilm()
        {
            var visual = new DrawingVisual();
            var size = new Size(Width, Height);
            using (var dc = visual.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush((Color)ColorConverter.ConvertFromString(ReportExport.FilmBackground)), null, new Rect(size));
                // The picture is drawn for the app's scale, as the app shows it.
                dc.PushTransform(new ScaleTransform(TrashPolkaInk.Scale, TrashPolkaInk.Scale));
                dc.DrawDrawing(TrashPolkaInk.DrawFrozen((Color)ColorConverter.ConvertFromString(ReportExport.FilmFill), new Size(Math.Ceiling(Width / TrashPolkaInk.Scale), Math.Ceiling(Height / TrashPolkaInk.Scale)), FilmInk.WindowSeed));
                dc.Pop();
            }
            var target = new RenderTargetBitmap(Width, Height, 96, 96, PixelFormats.Pbgra32);
            target.Render(visual);
            var jpeg = new JpegBitmapEncoder { QualityLevel = 50 };
            jpeg.Frames.Add(BitmapFrame.Create(target));
            using var file = new MemoryStream();
            jpeg.Save(file);
            return "data:image/jpeg;base64," + Convert.ToBase64String(file.ToArray());
        }

        // The ink shows at a quarter opacity, so coarser steps cannot be seen and let the PNGs compress to a fraction.
        private static byte Step(int value, int step) => (byte)Math.Min(255, (value + step / 2) / step * step);

        private static void Render(RenderTargetBitmap target, Color accent)
        {
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
                dc.DrawDrawing(TrashPolkaInk.DrawFrozen(accent, new Size(Width, Height), TrashPolkaInk.BackgroundSeed));
            target.Render(visual);
        }

        /// <summary>The picture as a PNG with at most 256 colors, about half the size of what the system's encoder writes.
        /// The accent's coverage has fewer than that. The ink has some hundred more, on one pixel in a thousand, and
        /// those take the nearest color that stays.</summary>
        private static string Png(byte[] bgra, int w, int h)
        {
            var counts = new Dictionary<int, int>();
            for (int i = 0; i < bgra.Length; i += 4)
            {
                int color = BitConverter.ToInt32(bgra, i);
                counts.TryGetValue(color, out int seen);
                counts[color] = seen + 1;
            }
            var colors = counts.OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key).Select(pair => pair.Key).ToList();
            // The commonest colors, then each time the one that lies furthest from all that are in.
            var palette = colors.Take(192).ToList();
            var left = colors.Skip(192).ToDictionary(color => color, color => palette.Min(kept => Distance(color, kept)));
            while (palette.Count < 256 && left.Count > 0)
            {
                int next = left.OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key).First().Key;
                palette.Add(next);
                left.Remove(next);
                foreach (int color in left.Keys.ToList()) left[color] = Math.Min(left[color], Distance(color, next));
            }
            var index = palette.Select((color, at) => (color, at)).ToDictionary(pair => pair.color, pair => (byte)pair.at);
            foreach (int color in left.Keys) index[color] = index[palette.OrderBy(kept => Distance(color, kept)).First()];

            var rows = new byte[h * (w + 1)];
            for (int y = 0, from = 0, to = 0; y < h; y++)
            {
                to++; // each row starts with 0: no filter
                for (int x = 0; x < w; x++, from += 4) rows[to++] = index[BitConverter.ToInt32(bgra, from)];
            }

            using var file = new MemoryStream();
            file.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A], 0, 8);
            Chunk(file, "IHDR", [.. BigEndian((uint)w), .. BigEndian((uint)h), 8, 3, 0, 0, 0]);
            Chunk(file, "PLTE", [.. palette.SelectMany(color => new[] { (byte)(color >> 16), (byte)(color >> 8), (byte)color })]);
            Chunk(file, "tRNS", [.. palette.Select(color => (byte)(color >> 24))]);
            Chunk(file, "IDAT", Zlib(rows));
            Chunk(file, "IEND", []);
            return "data:image/png;base64," + Convert.ToBase64String(file.ToArray());
        }

        // How far apart two colors look, which is less the more transparent they are.
        private static int Distance(int one, int other)
        {
            int a = (one >> 24) & 255, b = (other >> 24) & 255, most = Math.Abs(a - b);
            for (int shift = 0; shift < 24; shift += 8)
                most = Math.Max(most, Math.Abs(((one >> shift) & 255) * a - ((other >> shift) & 255) * b) / 255);
            return most;
        }

        private static byte[] BigEndian(uint value) => [(byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value];

        private static void Chunk(Stream file, string type, byte[] data)
        {
            byte[] body = [.. System.Text.Encoding.ASCII.GetBytes(type), .. data];
            uint crc = 0xFFFFFFFF;
            foreach (byte value in body)
            {
                crc ^= value;
                for (int bit = 0; bit < 8; bit++) crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320 : crc >> 1;
            }
            file.Write(BigEndian((uint)data.Length), 0, 4);
            file.Write(body, 0, body.Length);
            file.Write(BigEndian(~crc), 0, 4);
        }

        // .NET Framework has only the bare compression, without the two bytes before it and the checksum after it.
        private static byte[] Zlib(byte[] data)
        {
            using var packed = new MemoryStream();
            packed.Write([0x78, 0x9C], 0, 2);
            using (var deflate = new DeflateStream(packed, CompressionLevel.Optimal, leaveOpen: true)) deflate.Write(data, 0, data.Length);
            uint a = 1, b = 0;
            foreach (byte value in data) { a = (a + value) % 65521; b = (b + a) % 65521; }
            packed.Write(BigEndian((b << 16) | a), 0, 4);
            return packed.ToArray();
        }
    }
}
