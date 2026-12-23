using GamerHub.UI.ViewModels;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GamerHub.UI.Services;

public static class TierPoster
{
    private static Brush Paint(string hex) => (Brush)new BrushConverter().ConvertFromString(hex)!;

    // Draw the complete board independently of the visible window, its scroll position and DPI.
    public static BitmapSource Render(IReadOnlyList<TierRow> rows, TierList? list = null)
    {
        if (rows.Count == 0) throw new InvalidOperationException(T("Сначала добавьте хотя бы один тир.", "Add a tier first."));
        const int pad = 12, label = 184, pitch = 144;
        int artHeight = list?.Shape switch { "1:1" => 132, "16:9" => 74, _ => 198 };
        bool captions = list?.ShowTitles ?? true;
        int height = artHeight + (captions ? 54 : 16);
        int columns = Math.Clamp(rows.Max(r => r.Cards.Length), 3, 12);
        int width = label + columns * pitch + 3 * pad;
        int RowHeight(TierRow row) => row.Cards.Length == 0 ? 108 : (row.Cards.Length + columns - 1) / columns * height;
        int total = rows.Sum(row => RowHeight(row) + pad) + pad;
        double scale = Math.Min(1.5, Math.Min(15000d / total, Math.Sqrt(24000000d / width / total)));
        var visual = new DrawingVisual();
        var background = Paint("#100F18");
        var panel = Paint("#211E2E");
        using (var dc = visual.RenderOpen())
        {
            dc.PushTransform(new ScaleTransform(scale, scale));
            dc.DrawRectangle(background, null, new Rect(0, 0, width + 1, total + 1));
            int top = pad;
            foreach (var row in rows)
            {
                int rowHeight = RowHeight(row);
                dc.DrawRoundedRectangle(panel, null, new Rect(pad, top, width - 2 * pad, rowHeight), 12, 12);
                dc.DrawRoundedRectangle(Paint(row.Band.Color), null, new Rect(pad, top, label, rowHeight), 12, 12);
                Caption(dc, row.Band.Name, new Rect(pad + 9, top + 8, label - 18, rowHeight - 16),
                    row.Band.Name.Length <= 2 ? 62 : row.Band.Name.Length > 30 ? 18 : 24, Paint(row.Ink));
                for (int i = 0; i < row.Cards.Length; i++)
                {
                    var game = row.Cards[i];
                    int x = label + 2 * pad + (i % columns) * pitch + 6;
                    int y = top + (i / columns) * height + 8;
                    var art = new Rect(x, y, 132, artHeight);
                    dc.PushClip(new RectangleGeometry(art, 7, 7));
                    if ((game.BoardTile ?? ReadCover(game.Cover)) is { } image)
                    {
                        dc.DrawRectangle(new ImageBrush(image) { Stretch = Stretch.UniformToFill, Opacity = .28 }, null, art);
                        dc.DrawRectangle(new ImageBrush(image) { Stretch = Stretch.Uniform }, null, art);
                    }
                    else
                    {
                        dc.DrawRectangle(Paint(game.Accent), null, art);
                        Caption(dc, game.Title, new Rect(x + 6, y + 6, 120, artHeight - 12), 18, Brushes.White);
                    }
                    dc.Pop();
                    if (captions) Caption(dc, game.Title, new Rect(x, y + artHeight + 3, 132, 38), 13, Brushes.White);
                }
                top += rowHeight + pad;
            }
            dc.Pop();
        }
        var result = new RenderTargetBitmap((int)Math.Ceiling(width * scale), (int)Math.Ceiling(total * scale), 96, 96, PixelFormats.Pbgra32);
        result.Render(visual);
        result.Freeze();
        return result;
    }

    private static BitmapImage? ReadCover(string? path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            using var file = File.OpenRead(path);
            var image = new BitmapImage();
            image.BeginInit();
            image.DecodePixelWidth = 240;
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = file;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException
            or FormatException or ArgumentException or InvalidOperationException) { return null; }
    }

    private static void Caption(DrawingContext dc, string value, Rect box, double size, Brush ink)
    {
        var text = new FormattedText(value, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), size, ink, 1)
        {
            TextAlignment = TextAlignment.Center, MaxTextWidth = box.Width, MaxTextHeight = box.Height,
            Trimming = TextTrimming.CharacterEllipsis
        };
        dc.DrawText(text, new Point(box.X, box.Y + (box.Height - text.Height) / 2));
    }

    public static void Save(string path, IReadOnlyList<TierRow> rows, TierList? list = null)
    {
        var image = Render(rows, list);
        BitmapEncoder encoder = Path.GetExtension(path).ToLowerInvariant() is ".jpg" or ".jpeg"
            ? new JpegBitmapEncoder { QualityLevel = 95 } : new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var file = File.Create(temp)) encoder.Save(file);
            File.Move(temp, path, true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
