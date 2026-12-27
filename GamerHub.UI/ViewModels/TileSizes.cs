namespace GamerHub.UI.ViewModels;

public record TileSize(int Percent)
{
    public override string ToString() => $"{Percent}%";
}

public partial class MainViewModel
{
    public TileSize[] Sizes { get; } = [new(75), new(90), new(100), new(115), new(130), new(150)];

    public int CoverScale
    {
        get => Settings.CoverScale;
        set
        {
            if (value == CoverScale || !Sizes.Any(s => s.Percent == value)) return;
            Settings.CoverScale = value;
            Try(() => Settings.Save(DataFolder));
            OnPropertyChanged();
        }
    }

    public int AlbumScale => Settings.AlbumScale;
    public int PhotoScale => Settings.PhotoScale;

    public int GalleryScale
    {
        get => !ShowFolders ? Settings.PhotoScale : Settings.AlbumScale;
        set
        {
            if (value == GalleryScale || !Sizes.Any(s => s.Percent == value)) return;
            if (!ShowFolders) Settings.PhotoScale = value;
            else Settings.AlbumScale = value;
            OnPropertyChanged(!ShowFolders ? nameof(PhotoScale) : nameof(AlbumScale));
            Try(() => Settings.Save(DataFolder));
            OnPropertyChanged();
        }
    }
}
