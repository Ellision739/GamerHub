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
        if (card.Data.MarkedRemoved) throw new InvalidOperationException("Игра помечена как удалённая. Измените отметку в меню игры.");
        var path = card.LaunchFile;
        if (!File.Exists(path) || !path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Файл игры не найден. Укажите EXE в карточке игры.");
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
    private void Edit(GameCard? card) => Try(() =>
    {
        if (card == null) return;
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
        _store.SetFavorite(card.Id, !card.IsFavorite);
        Reload();
    });

    [RelayCommand]
    private void Hide(GameCard card) => Try(() =>
    {
        if (Running == card.Id) throw new InvalidOperationException("Сначала выйдите из игры.");
        card.Data.Hidden = !card.Data.Hidden;
        _store.SaveGame(card.Data);
        Filter = "Все игры";
        Query = "";
        _tracker.Refresh();
        Reload();
        Navigate(AppSection.Library);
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
        _store.SetAlbumFavorite(folder.Owner.Id, folder.Owner.Standalone, !folder.IsFavorite);
        Reload();
    });

    [RelayCommand]
    private void FavoritePhoto(Photo photo) => Try(() =>
    {
        _store.TogglePhoto(photo.Image.Id);
        Reload();
    });

    [RelayCommand]
    private void ViewPhoto(Photo photo) => Try(() => Dialogs.Preview(photo));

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

    [RelayCommand] private Task Import(AlbumTarget? card) => ImportAsyncCore(card, false);
    [RelayCommand] private Task ImportFolder(AlbumTarget? card) => ImportAsyncCore(card, true);

    private async Task ImportAsyncCore(AlbumTarget? card, bool folder)
    {
        if (Importing) return;
        try
        {
            card ??= PickAlbum(false);
            if (card == null) return;
            IEnumerable<string> files;
            if (folder)
            {
                var dialog = new OpenFolderDialog { Title = "Папка снимков вместе с подпапками" };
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
            }
            if (folder || report.Duplicates + report.Skipped > 0)
                MessageBox.Show($"Добавлено — {report.Added}. Повторов — {report.Duplicates}. Пропущено — {report.Skipped}.", "Импорт снимков");
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { MessageBox.Show(ex.GetBaseException().Message, "Импорт снимков"); }
        finally
        {
            _importStop = null;
            Importing = false;
            Reload();
        }
    }

    public bool CoversConnected => _covers.Enabled;
    public string ScreenshotsFolder => Path.Combine(DataFolder, "Screenshots");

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

    [RelayCommand]
    private void OpenFolder() => Try(() => Process.Start(new ProcessStartInfo(DataFolder) { UseShellExecute = true }));
}
