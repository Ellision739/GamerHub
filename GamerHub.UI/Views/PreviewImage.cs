using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GamerHub.UI.Views;

public static class PreviewImage
{
    public static readonly DependencyProperty PathProperty = DependencyProperty.RegisterAttached(
        "Path", typeof(string), typeof(PreviewImage), new PropertyMetadata(null, Changed));

    public static string? GetPath(DependencyObject target) => (string?)target.GetValue(PathProperty);
    public static void SetPath(DependencyObject target, string? value) => target.SetValue(PathProperty, value);

    private static readonly SemaphoreSlim Workers = new(3);
    private static readonly Dictionary<(string Path, int Width, DateTime Modified), BitmapSource> Cache = [];
    private const int Capacity = 128;

    private static async void Changed(DependencyObject target, DependencyPropertyChangedEventArgs args)
    {
        Apply(target, null);
        if (args.NewValue is not string { Length: > 0 } path) return;
        try
        {
            if (Uri.TryCreate(path, UriKind.Absolute, out var uri) && uri.Scheme == "https")
            {
                Apply(target, new BitmapImage(uri));
                return;
            }

            var width = target switch { Image { Width: <= 32 } => 48, Border { Width: 276 } => 448, _ => 256 };
            await Workers.WaitAsync();
            try
            {
                // A row may have been recycled while its artwork was waiting.
                if (GetPath(target) != path) return;
                var image = await Task.Run(() => Read(path, width));
                if (GetPath(target) == path) Apply(target, image);
            }
            finally { Workers.Release(); }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException
            or ArgumentException or FormatException or InvalidOperationException) { }
    }

    private static BitmapSource Read(string path, int width)
    {
        var key = (path, width, File.GetLastWriteTimeUtc(path));
        lock (Cache)
            if (Cache.TryGetValue(key, out var cached)) return cached;

        using var input = File.OpenRead(path);
        var image = new BitmapImage();
        image.BeginInit();
        image.StreamSource = input;
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.DecodePixelWidth = width;
        image.EndInit();
        image.Freeze();
        lock (Cache)
        {
            if (Cache.Count >= Capacity) Cache.Remove(Cache.Keys.First());
            Cache[key] = image;
        }
        return image;
    }

    private static void Apply(DependencyObject target, ImageSource? source)
    {
        if (target is Image image) image.Source = source;
        if (target is Border border)
            border.Background = source == null ? null : new ImageBrush(source) { Stretch = Stretch.UniformToFill };
    }
}
