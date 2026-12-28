using CommunityToolkit.Mvvm.Input;
using GamerHub.Domain.Entities;
using GamerHub.UI.Views;
using Microsoft.Win32;
using System.Diagnostics;
using System.IO;
using System.Windows;

namespace GamerHub.UI.ViewModels;

public partial class MainViewModel
{
    private static void Try(Action action)
    {
        try { action(); }
        catch (Exception ex) { MessageBox.Show(ex.GetBaseException().Message, "GameJournal", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    [RelayCommand]
    private void Launch(GameCard? card) => Try(() =>
    {
        if (card == null || Running == card.Id) return;
        if (card.Data.MarkedRemoved) throw new InvalidOperationException(T("Игра помечена как удалённая. Измените отметку в меню игры.", "Marked as uninstalled. Change this in the game menu."));
        var path = card.LaunchFile;
        if (!File.Exists(path) || !path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(T("Файл игры не найден. Укажите EXE в карточке игры.", "Game file not found. Select the executable in game details."));
        using var process = Process.Start(new ProcessStartInfo(path) { WorkingDirectory = Path.GetDirectoryName(path)!, UseShellExecute = false });
    });

    [RelayCommand]
    private void AddGame() => Try(() =>
    {
        var path = Dialogs.PickExe();
        if (path == null) return;
        var existing = _all.FirstOrDefault(g => string.Equals(g.Data.ExecutablePath, path, StringComparison.OrdinalIgnoreCase));
        if (existing != null) { Open(existing); return; }
        Edit(new GameCard(new Game { Title = Path.GetFileNameWithoutExtension(path), ExecutablePath = path }));
    });

    [RelayCommand]
    private void AddPastGame() => Try(() =>
    {
        var search = new TitleSearch(_covers, pastGame: true);
        if (search.ShowDialog() != true) return;
        var title = search.Extra?.Title ?? search.NameEntered;
        var existing = Games.FirstOrDefault(g => g.Title.Equals(title, StringComparison.OrdinalIgnoreCase));
        if (existing != null) { Open(existing); return; }
        Edit(new GameCard(new Game { Title = title, CoverImagePath = search.Extra?.CoverPath,
            Status = Domain.Enums.GameStatus.Completed }));
    });

    [RelayCommand]
    private void Edit(GameCard? card) => Try(() =>
    {
        if (card == null) return;
        if (!FlushNote()) return;
        Dialogs.EditGame(card, updated =>
        {
            _store.SaveGame(updated);
            _tracker.Refresh(string.IsNullOrWhiteSpace(updated.Genre));
            Reload();
            Open(_all.Single(g => g.Id == updated.Id));
        });
    });

    [RelayCommand]
    private void Favorite(GameCard card) => Try(() =>
    {
        var favorite = !card.IsFavorite;
        var genre = _store.SetFavorite(card.Id, favorite);
        card.SetFavorite(favorite);
        if (card.Data.Genre != genre)
        {
            card.SetGenre(genre);
            OnPropertyChanged(nameof(AvailableGenres));
            RefreshFilters();
        }
        else if (Filter == T("♥ Избранное", "♥ Favorites")) RefreshFilters();
    });

    [RelayCommand]
    private async Task SteamPage(GameCard card)
    {
        var url = "https://store.steampowered.com/search/?term=" + Uri.EscapeDataString(card.Title);
        if (await _genres.AppIdAsync(card.Title, default) is int id)
            url = $"https://store.steampowered.com/app/{id}/";
        Try(() => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }));
    }

    [RelayCommand]
    private void DeleteGame(GameCard card) => Try(() =>
    {
        if (Importing || Running == card.Id)
            throw new InvalidOperationException(T("Дождитесь окончания импорта или выйдите из игры.", "Finish importing or exit the game first."));
        if (!Dialogs.ConfirmRemoval(T(
            $"Удалить «{card.Title}» из библиотеки? История, оценки и заметки будут удалены безвозвратно. Игра исчезнет из тир-листов. Файлы игры и снимки останутся.",
            $"Remove “{card.Title}” from the library? Its history, ratings and notes will be permanently deleted. It will disappear from tier lists. Game files and screenshots will be kept."))) return;
        if (Running == card.Id || !FlushNote()) return;
        RemoveFromLibrary(card);
    });

    private void RemoveFromLibrary(GameCard card)
    {
        _store.DeleteGame(card.Id);
        _tracker.Refresh(notify: false);
        if (SelectedSection == AppSection.Details) Navigate(AppSection.Library);
        _all = _all.Where(g => g.Id != card.Id).ToArray();
        RebuildViews();
    }

    [RelayCommand]
    private void Hide(GameCard card) => Try(() =>
    {
        if (Running == card.Id) throw new InvalidOperationException(T("Сначала выйдите из игры.", "Exit the game first."));
        var hide = !card.Data.Hidden;
        if (hide && !Dialogs.Confirm(
            T($"Скрыть «{card.Title}» и её снимки? Учёт времени приостановится. Вернуть игру можно в настройках в разделе «Скрытые игры».",
              $"Hide “{card.Title}” and its screenshots? Tracking will pause. Restore the game in Settings under Hidden games."),
            T("Скрыть игру", "Hide game"), T("Скрыть", "Hide"))) return;
        if (!FlushNote()) return;
        _store.SetHidden(card.Id, hide);
        _tracker.Refresh(scan: !hide && !card.Installed);
        Reload();
        if (SelectedSection == AppSection.Details) Navigate(AppSection.Library);
    });

    [RelayCommand]
    private void Rate(Play play) => Try(() => Dialogs.Rate(play, (stars, comment) =>
    {
        _store.RateSession(play.Entry.Id, stars, comment);
        Reload();
    }));

    [RelayCommand]
    private void FavoriteAlbum(AlbumFolder folder) => Try(() =>
    {
        var favorite = !folder.IsFavorite;
        _store.SetAlbumFavorite(folder.Owner.Id, folder.Owner.Standalone, favorite);
        folder.SetFavorite(favorite);
        if (_all.FirstOrDefault(g => g.Id == folder.Owner.Id) is { } game)
            game.Data.AlbumFavorite = favorite;
        if (FavoritesFirst || FolderFilter == AlbumFilter.Favorites)
        {
            OnPropertyChanged(nameof(Albums));
            OnPropertyChanged(nameof(VisibleAlbums));
        }
    });

    [RelayCommand]
    private void FavoritePhoto(Photo photo) => Try(() =>
    {
        photo.SetFavorite(_store.TogglePhoto(photo.Image.Id));
        // A running game may have refreshed the album while the viewer was open.
        var current = Photos.FirstOrDefault(p => p.Image.Id == photo.Image.Id);
        if (current != null && !ReferenceEquals(current, photo)) current.SetFavorite(photo.IsFavorite);
        if (FavoritesFirst) OnPropertyChanged(nameof(Gallery));
    });

    [RelayCommand]
    private void ViewPhoto(Photo photo) => Try(() =>
    {
        if (photo.IsVideo)
        {
            if (!File.Exists(photo.Image.FilePath)) throw new FileNotFoundException(T("Видеофайл не найден.", "Video file not found."));
            Process.Start(new ProcessStartInfo(photo.Image.FilePath) { UseShellExecute = true });
            return;
        }
        var photos = (SelectedSection == AppSection.Details ? DetailPhotos : Gallery).Where(p => !p.IsVideo).ToArray();
        var viewer = new PhotoViewer(photos, photo, Importing ? null : _store.RenamePhoto, FavoritePhoto)
            { Owner = System.Windows.Application.Current.MainWindow };
        viewer.ShowDialog();
        if (viewer.Renamed) Reload();
    });

    [CommunityToolkit.Mvvm.ComponentModel.ObservableProperty] private bool _importing;
    private CancellationTokenSource? _importStop;
    [RelayCommand] private void StopImport() => _importStop?.Cancel();
    private AlbumTarget? PickAlbum(bool create)
    {
        var dialog = new TitleSearch(_targets.Where(t => !t.Hidden).ToArray(), create);
        if (dialog.ShowDialog() != true) return null;
        var target = dialog.Album;
        if (target != null && (!create || target.Standalone)) return target;
        var id = _store.CreateAlbum(target?.Title ?? dialog.NameEntered, target?.Id);
        Reload();
        return _targets.Single(t => t.Id == id);
    }

    [RelayCommand] private void CreateAlbum() => Try(() =>
    {
        if (PickAlbum(true) is not { } target) return;
        Album = target.Id;
    });

    [RelayCommand]
    private void RenameAlbum(AlbumTarget target)
    {
        if (Importing) return;
        Dialogs.NameItem(T("Переименовать папку", "Rename folder"), target.Title, name =>
        {
            _store.RenameAlbum(target.Id, name);
            Reload();
        });
    }

    [RelayCommand]
    private void RenamePhoto(Photo photo)
    {
        if (Importing) return;
        Dialogs.NameItem(photo.IsVideo ? T("Переименовать видео", "Rename video") : T("Переименовать снимок", "Rename screenshot"), photo.Name, name =>
        {
            _store.RenamePhoto(photo.Image.Id, name);
            Reload();
        });
    }

    public Task DropPhotos(string[] files) => CurrentAlbum == null ? Task.CompletedTask : ImportAsyncCore(CurrentAlbum, false, files);

    [RelayCommand] private Task Import(AlbumTarget? card) => ImportAsyncCore(card, false);
    [RelayCommand] private Task ImportFolder(AlbumTarget? card) => ImportAsyncCore(card, true);

    private async Task ImportAsyncCore(AlbumTarget? card, bool folder, string[]? dropped = null)
    {
        if (Importing) return;
        try
        {
            card ??= PickAlbum(false);
            if (card == null) return;
            IEnumerable<string> files;
            if (dropped != null) files = dropped;
            else if (folder)
            {
                var dialog = new OpenFolderDialog { Title = T("Папка снимков вместе с подпапками", "Screenshot folder including subfolders") };
                if (dialog.ShowDialog() != true) return;
                files = Services.JournalStore.FolderImages(dialog.FolderName);
            }
            else
            {
                var picker = new OpenFileDialog { Filter = Dialogs.Images, Multiselect = true };
                if (picker.ShowDialog() != true) return;
                files = picker.FileNames;
            }
            Importing = true;
            using var stop = new CancellationTokenSource();
            _importStop = stop;
            var report = await Task.Run(() => _store.ImportImages(card.Id, files, stop.Token));
            if (SelectedSection == AppSection.Gallery && (Album == null || Album == card.Id))
            {
                Album = card.Id;
                MediaMode = MediaFilter.Overview;
                GalleryQuery = "";
            }
            if (folder || report.Duplicates + report.Skipped > 0)
                MessageBox.Show((Locale.English ? $"Added {report.Added}. Duplicates {report.Duplicates}. Skipped {report.Skipped}." : $"Добавлено — {report.Added}. Повторов — {report.Duplicates}. Пропущено — {report.Skipped}."), T("Импорт снимков", "Import screenshots"));
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { MessageBox.Show(ex.GetBaseException().Message, T("Импорт снимков", "Import screenshots")); }
        finally
        {
            _importStop = null;
            Importing = false;
            Reload();
        }
    }

    public bool CoversConnected => _covers.Enabled;
    public string ScreenshotsFolder => _store.ScreenshotsRoot;

    public async Task ConnectCoversAsync(string key, CancellationToken token)
    {
        await _covers.ConnectAsync(key, token);
        OnPropertyChanged(nameof(CoversConnected));
        if (Settings.Covers) _tracker.Refresh(true);
    }

    [RelayCommand]
    private void OpenScreenshots() => Try(() =>
    {
        Directory.CreateDirectory(ScreenshotsFolder);
        Process.Start(new ProcessStartInfo(ScreenshotsFolder) { UseShellExecute = true });
    });

}
