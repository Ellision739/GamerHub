using CommunityToolkit.Mvvm.Input;

namespace GamerHub.UI.ViewModels;

public partial class MainViewModel
{
    private AppSection _detailOrigin = AppSection.Library;
    private (Guid? Album, MediaFilter Mode, string Query, string FolderQuery) _galleryOrigin;
    private bool _restoringHome;

    public bool CanPlaySelected => Selected?.CanQuickPlay == true;
    public string DetailPlayLabel => Selected?.IsRunning == true
        ? T("В игре", "Playing") : T("▶  Играть", "▶  Play");

    public string DetailBackLabel => _detailOrigin switch
    {
        AppSection.Home => T("На главную", "Back to home"),
        AppSection.Gallery => T("В галерею", "Back to gallery"),
        _ => T("В библиотеку", "Back to library")
    };

    private void RememberOrigin()
    {
        // Editing or changing the cover can reopen the same game.
        if (SelectedSection == AppSection.Details) return;
        _detailOrigin = SelectedSection is AppSection.Home or AppSection.Gallery
            ? SelectedSection : AppSection.Library;
        _galleryOrigin = (Album, MediaMode, GalleryQuery, _folderQuery);
        OnPropertyChanged(nameof(DetailBackLabel));
    }

    [RelayCommand]
    private void ReturnFromDetails()
    {
        if (SelectedSection != AppSection.Details || !FlushNote()) return;
        _restoringHome = _detailOrigin == AppSection.Home;
        try { SelectedSection = _detailOrigin; }
        finally { _restoringHome = false; }
        if (_detailOrigin != AppSection.Gallery) return;
        UpdateFolderQuery(_galleryOrigin.FolderQuery);
        if (_galleryOrigin.Album is Guid id && !_targets.Any(a => a.Id == id))
        {
            GalleryQuery = _galleryOrigin.FolderQuery;
            return;
        }
        Album = _galleryOrigin.Album;
        MediaMode = _galleryOrigin.Mode;
        GalleryQuery = _galleryOrigin.Query;
    }

    [RelayCommand]
    private void FindGenre(string genre)
    {
        if (!FlushNote() || !AvailableGenres.Contains(genre)) return;
        Query = "";
        Filter = T("Все игры", "All games");
        GenreFilter = genre;
        SelectedSection = AppSection.Library;
    }

    public bool GoBack()
    {
        switch (SelectedSection)
        {
            case AppSection.Details: ReturnFromDetails(); break;
            case AppSection.Gallery when InsideAlbum: ShowAlbum(null); break;
            case AppSection.Gallery when !ShowFolders: MediaMode = MediaFilter.Overview; break;
            case AppSection.Tiers when ActiveList != null: ActiveList = null; break;
            default: return false;
        }
        return true;
    }
}
