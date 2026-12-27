using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace GamerHub.UI.ViewModels;

public enum MediaFilter { Overview, Pictures, Videos }

public partial class MainViewModel
{
    [ObservableProperty] private MediaFilter _mediaMode;
    [ObservableProperty] private string _galleryQuery = "";
    private string _folderQuery = "";

    public bool ShowFolders => AtGalleryRoot && MediaMode == MediaFilter.Overview;
    public string OverviewLabel => InsideAlbum ? T("Все файлы", "All files") : T("Папки", "Folders");
    public string GalleryPrompt => ShowFolders ? T("Поиск папки", "Find a folder")
        : InsideAlbum ? T("Название или дата", "Name or date") : T("Игра, файл или дата", "Game, file or date");
    public string GalleryEmpty => GalleryQuery.Trim().Length != 0 ? T("Совпадений нет", "No matches")
        : ShowFolders ? T("Здесь появятся папки игр", "Your game folders will appear here")
        : MediaMode == MediaFilter.Videos ? T("Здесь пока нет видео", "No videos yet")
        : MediaMode == MediaFilter.Pictures ? T("Здесь пока нет снимков", "No screenshots yet")
        : T("Папка пуста. Добавьте снимки.", "Empty folder. Add a screenshot to get started.");

    public IEnumerable<AlbumFolder> VisibleAlbums
    {
        get
        {
            // Keep the folder grid and its scroll position intact while browsing files.
            if (string.IsNullOrWhiteSpace(_folderQuery)) return Albums;
            var search = new CollectionSearch(_folderQuery);
            return Albums.Where(a => search.Matches(a.Label));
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
            return FavoritesFirst ? files.OrderByDescending(p => p.IsFavorite) : files;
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
