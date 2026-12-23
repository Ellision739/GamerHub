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
    private static readonly DependencyProperty RequestProperty = DependencyProperty.RegisterAttached(
        "Request", typeof(CancellationTokenSource), typeof(PreviewImage));

    private readonly record struct Key(string Path, int Width, DateTime Modified);
    private sealed record Entry(Key Key, BitmapSource Image, long Bytes);

    // Keep hot thumbnails when scanning a large album. Bound actual pixel storage, not file count.
    private const long Limit = 80 * 1024 * 1024;
    private static readonly Dictionary<Key, LinkedListNode<Entry>> Cache = [];
    private static readonly LinkedList<Entry> Recent = new();
    private static long _bytes;

    private static async void Changed(DependencyObject target, DependencyPropertyChangedEventArgs args)
    {
        (target.GetValue(RequestProperty) as CancellationTokenSource)?.Cancel();
        Apply(target, null);
        if (args.NewValue is not string { Length: > 0 } path) return;
        using var request = new CancellationTokenSource();
        target.SetValue(RequestProperty, request);
        try
        {
            if (Uri.TryCreate(path, UriKind.Absolute, out var uri) && uri.Scheme == "https")
            {
                Apply(target, new BitmapImage(uri));
                return;
            }

            var width = target switch { Tiers.TierPiece => 112, Image { Width: <= 32 } => 48, Border { Width: 276 } => 320, _ => 224 };
            var image = await LoadAsync(path, width, request.Token);
            if (!request.IsCancellationRequested) Apply(target, image);
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException
            or ArgumentException or FormatException or InvalidOperationException) { }
        finally
        {
            if (target.GetValue(RequestProperty) == request) target.ClearValue(RequestProperty);
        }
    }

    private static async Task<BitmapSource> LoadAsync(string path, int width, CancellationToken token)
    {
        await Workers.WaitAsync(token).ConfigureAwait(false);
        try { return await Task.Run(() => Read(path, width), token).ConfigureAwait(false); }
        finally { Workers.Release(); }
    }

    private static BitmapSource Read(string path, int width)
    {
        var key = new Key(path, width, File.GetLastWriteTimeUtc(path));
        lock (Cache)
        {
            if (Cache.TryGetValue(key, out var cached))
            {
                Recent.Remove(cached);
                Recent.AddFirst(cached);
                return cached.Value.Image;
            }
        }

        using var input = File.OpenRead(path);
        var image = new BitmapImage();
        image.BeginInit();
        image.StreamSource = input;
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.DecodePixelWidth = width;
        image.EndInit();
        image.Freeze();
        var size = (long)image.PixelWidth * image.PixelHeight * Math.Max(4, (image.Format.BitsPerPixel + 7) / 8);
        if (size > Limit) return image;
        lock (Cache)
        {
            if (Cache.TryGetValue(key, out var existing)) return existing.Value.Image;
            while (_bytes + size > Limit && Recent.Last is { } oldest)
            {
                _bytes -= oldest.Value.Bytes;
                Cache.Remove(oldest.Value.Key);
                Recent.RemoveLast();
            }
            Cache.Add(key, Recent.AddFirst(new Entry(key, image, size)));
            _bytes += size;
        }
        return image;
    }

    private static void Apply(DependencyObject target, ImageSource? source)
    {
        if (target is Tiers.TierPiece piece) piece.SetThumbnail(source);
        if (target is Image image) image.Source = source;
        if (target is Border border)
            border.Background = source == null ? null : new ImageBrush(source) { Stretch = Stretch.UniformToFill };
    }
}
