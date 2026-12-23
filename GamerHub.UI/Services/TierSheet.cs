using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;

namespace GamerHub.UI.Services;

public record TileBounds(int X, int Y, int Width, int Height);

// Keep the imported artwork independent from library covers and from changes to the ranking.
public sealed class TierSheet
{
    public string FilePath { get; init; } = "";
    public Dictionary<Guid, TileBounds> Tiles { get; init; } = [];
    private BitmapImage? _source;
    private readonly Dictionary<Guid, BitmapSource> _cache = [];

    public BitmapSource? GetTile(Guid id)
    {
        if (_cache.TryGetValue(id, out var cached)) return cached;
        if (!Tiles.TryGetValue(id, out var area)) return null;
        if (_source == null)
        {
            if (!File.Exists(FilePath)) return null;
            try
            {
                using var stream = File.OpenRead(FilePath);
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.StreamSource = stream;
                image.EndInit();
                image.Freeze();
                _source = image;
            }
            catch (Exception ex) when (ex is IOException or NotSupportedException or UnauthorizedAccessException
                or ArgumentException or FormatException or InvalidOperationException) { return null; }
        }
        if (area.X < 0 || area.Y < 0 || area.Width <= 0 || area.Height <= 0 ||
            area.X > _source.PixelWidth - area.Width || area.Y > _source.PixelHeight - area.Height) return null;
        var tile = new CroppedBitmap(_source, new Int32Rect(area.X, area.Y, area.Width, area.Height));
        tile.Freeze();
        return _cache[id] = tile;
    }
}
