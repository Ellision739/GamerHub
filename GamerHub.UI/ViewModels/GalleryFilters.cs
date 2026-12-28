using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace GamerHub.UI.ViewModels;

public enum AlbumFilter { All, Favorites, Pictures, Videos, Empty }
public enum GallerySort { Newest, Oldest, Title, Count }
public enum MediaFilter { Overview, Pictures, Videos }

public partial class MainViewModel
{
    [ObservableProperty] private MediaFilter _mediaMode;
    [ObservableProperty] private string _galleryQuery = "";
    private string _folderQuery = "";
    private AlbumFolder[] _albums = [];
    [ObservableProperty] private AlbumFilter _folderFilter;
    [ObservableProperty] private GallerySort _albumOrder;
    [ObservableProperty] private GallerySort _fileOrder;

    partial void OnFolderFilterChanged(AlbumFilter value)
    {
        OnPropertyChanged(nameof(VisibleAlbums));
        OnPropertyChanged(nameof(GalleryEmpty));
    }
    partial void OnAlbumOrderChanged(GallerySort value) => OnPropertyChanged(nameof(VisibleAlbums));
    public string FileOrderKey => $"{Album}/{MediaMode}/{FileOrder}";

    partial void OnFileOrderChanged(GallerySort value)
    {
        OnPropertyChanged(nameof(FileOrderKey));
        OnPropertyChanged(nameof(Gallery));
    }

    // Group once per reload. Searching and sorting should only touch album metadata.
    private void BuildAlbums()
    {
        var media = Photos.ToLookup(p => p.Game.Id);
        var created = _all.Where(g => g.Data.HasAlbum).Select(g => g.Id).ToHashSet();
        var covers = _targets.Where(t => !t.Standalone && !t.Hidden && t.Picture != null)
            .ToLookup(t => t.Title, StringComparer.OrdinalIgnoreCase);
        _albums = _targets.Where(t => t.Standalone || created.Contains(t.Id) || media.Contains(t.Id))
            .Select(t =>
            {
                var files = media[t.Id];
                var cover = t.Standalone ? covers[t.Title].FirstOrDefault()?.Picture : t.Picture;
                var scene = files.FirstOrDefault(p => !p.IsVideo)?.Image.FilePath;
                return new AlbumFolder(t, files.FirstOrDefault(), files.Count(), files.Count(p => p.IsVideo), cover, scene);
            }).ToArray();
    }

    public IEnumerable<AlbumFolder> Albums => _albums.OrderByDescending(a => FavoritesFirst && a.IsFavorite)
        .ThenByDescending(a => a.Preview?.Image.CreatedAt).ThenBy(a => a.Label, TitleComparer);

    private static StringComparer TitleComparer => StringComparer.Create(Locale.Culture, ignoreCase: true);

    public bool ShowFolders => AtGalleryRoot && MediaMode == MediaFilter.Overview;
    public string OverviewLabel => InsideAlbum ? T("Все файлы", "All files") : T("Папки", "Folders");
    public string GalleryPrompt => ShowFolders ? T("Поиск папки", "Find a folder")
        : InsideAlbum ? T("Название или дата", "Name or date") : T("Игра, файл или дата", "Game, file or date");
    public string GalleryEmpty => !string.IsNullOrWhiteSpace(GalleryQuery) || (ShowFolders && FolderFilter != AlbumFilter.All) ? T("Совпадений нет", "No matches")
        : ShowFolders ? T("Здесь появятся папки игр", "Your game folders will appear here")
        : MediaMode == MediaFilter.Videos ? T("Здесь пока нет видео", "No videos yet")
        : MediaMode == MediaFilter.Pictures ? T("Здесь пока нет снимков", "No screenshots yet")
        : T("Папка пуста. Добавьте снимки.", "Empty folder. Add a screenshot to get started.");

    public IEnumerable<AlbumFolder> VisibleAlbums
    {
        get
        {
            // Keep the folder grid and its scroll position intact while browsing files.
            var search = string.IsNullOrWhiteSpace(_folderQuery) ? null : new CollectionSearch(_folderQuery);
            var filtered = _albums.Where(a => (search == null || search.Matches(a.Label)) && (FolderFilter switch
            {
                AlbumFilter.Favorites => a.IsFavorite,
                AlbumFilter.Pictures => a.HasPictures,
                AlbumFilter.Videos => a.HasVideos,
                AlbumFilter.Empty => a.Count == 0,
                _ => true
            }));
            var sorted = filtered.OrderByDescending(a => FavoritesFirst && a.IsFavorite);
            return (AlbumOrder switch
            {
                GallerySort.Title => sorted,
                GallerySort.Count => sorted.ThenByDescending(a => a.Count),
                GallerySort.Oldest => sorted.ThenBy(a => a.Preview?.Image.CreatedAt ?? DateTime.MaxValue),
                _ => sorted.ThenByDescending(a => a.Preview?.Image.CreatedAt)
            }).ThenBy(a => a.Label, TitleComparer);
        }
    }

    public IEnumerable<Photo> Gallery
    {
        get
        {
            if (ShowFolders) return [];
            var files = Photos.Where(p => (!InsideAlbum || p.Game.Id == Album) &&
                (MediaMode == MediaFilter.Overview || p.IsVideo == (MediaMode == MediaFilter.Videos)));
            if (!string.IsNullOrWhiteSpace(GalleryQuery))
            {
                var search = new CollectionSearch(GalleryQuery);
                files = files.Where(p => search.Matches(p.SearchText));
            }
            // Photos are already newest first. LINQ keeps that order within each group.
            if (!FavoritesFirst && FileOrder == GallerySort.Newest) return files;
            var sorted = files.OrderByDescending(p => FavoritesFirst && p.IsFavorite);
            return FileOrder switch
            {
                GallerySort.Title => sorted.ThenBy(p => p.Name, TitleComparer),
                GallerySort.Oldest => sorted.ThenBy(p => p.Image.CreatedAt),
                _ => sorted
            };
        }
    }

    [RelayCommand] private void SwitchMedia(MediaFilter mode) => MediaMode = mode;

    partial void OnGalleryQueryChanged(string value)
    {
        if (ShowFolders) UpdateFolderQuery(value);
        else OnPropertyChanged(nameof(Gallery));
        OnPropertyChanged(nameof(GalleryEmpty));
    }

    private void UpdateFolderQuery(string value)
    {
        if (_folderQuery == value) return;
        _folderQuery = value;
        OnPropertyChanged(nameof(VisibleAlbums));
    }

    partial void OnMediaModeChanged(MediaFilter value)
    {
        if (ShowFolders) UpdateFolderQuery(GalleryQuery);
        RefreshGallery();
    }

    private void RefreshGallery()
    {
        OnPropertyChanged(nameof(FileOrderKey));
        OnPropertyChanged(nameof(ShowFolders));
        OnPropertyChanged(nameof(AlbumTitle));
        OnPropertyChanged(nameof(OverviewLabel));
        OnPropertyChanged(nameof(GalleryPrompt));
        OnPropertyChanged(nameof(GalleryEmpty));
        OnPropertyChanged(nameof(GalleryScale));
        OnPropertyChanged(nameof(Gallery));
    }

    public IEnumerable<Photo> DetailPreview => DetailPhotos.Take(4);
    public string AlbumLink => T("Открыть папку", "Open folder") + $"   ·   {DetailPhotos.Count()}   →";
    public bool HasDetailMedia => DetailPhotos.Any();

    [RelayCommand]
    private void OpenGameAlbum()
    {
        if (Selected == null || !FlushNote()) return;
        SelectedSection = AppSection.Gallery;
        Album = Selected.Id;
    }

    public bool HasAlbumGame => CurrentAlbum is { Standalone: false, Hidden: false };
    [RelayCommand] private void OpenAlbumGame() => Open(Games.FirstOrDefault(g => g.Id == Album));
}
