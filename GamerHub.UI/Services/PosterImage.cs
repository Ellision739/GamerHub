using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace GamerHub.UI.Services;

public static class PosterImage
{
    public const int Width = 600, Height = 900;

    public static BitmapSource Fit(string source)
    {
        using var file = File.OpenRead(source);
        var decoder = BitmapDecoder.Create(file, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
        var frame = decoder.Frames[0];
        if (frame.PixelWidth < 1 || frame.PixelHeight < 1 || (long)frame.PixelWidth * frame.PixelHeight > 100_000_000)
            throw new InvalidDataException("Выберите изображение до 100 мегапикселей.");
        var ratio = Math.Min((double)Width / frame.PixelWidth, (double)Height / frame.PixelHeight);
        var w = frame.PixelWidth * ratio;
        var h = frame.PixelHeight * ratio;
        var visual = new DrawingVisual();
        var area = new Rect(0, 0, Width, Height);
        var backdrop = new DrawingVisual { Effect = new BlurEffect { Radius = 36 } };
        using (var dc = backdrop.RenderOpen())
        {
            dc.DrawRectangle(new ImageBrush(frame) { Stretch = Stretch.UniformToFill }, null, new Rect(-40, -40, Width + 80, Height + 80));
        }
        var layers = new ContainerVisual();
        layers.Children.Add(backdrop);
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(85, 15, 13, 23)), null, area);
            dc.DrawImage(frame, new Rect((Width - w) / 2, (Height - h) / 2, w, h));
        }
        layers.Children.Add(visual);
        var output = new RenderTargetBitmap(Width, Height, 96, 96, PixelFormats.Pbgra32);
        output.Render(layers);
        output.Freeze();
        return output;
    }

    public static string Save(BitmapSource picture, string root)
    {
        var folder = Directory.CreateDirectory(Path.Combine(root, "Covers", "Custom"));
        var path = Path.Combine(folder.FullName, $"{Guid.NewGuid():N}.png");
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(picture));
        using var output = new FileStream(path, FileMode.CreateNew);
        png.Save(output);
        return path;
    }
}
