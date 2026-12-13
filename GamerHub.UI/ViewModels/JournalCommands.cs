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
            _tracker.Refresh();
            Reload();
            Open(_all.Single(g => g.Id == updated.Id));
        });
    });

    [RelayCommand]
    private void Favorite(GameCard card) => Try(() =>
    {
        card.Data.IsFavorite = !card.Data.IsFavorite;
        _store.SaveGame(card.Data);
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
    private void FavoritePhoto(Photo photo) => Try(() =>
    {
        _store.TogglePhoto(photo.Image.Id);
        Reload();
    });

    [RelayCommand]
    private void ViewPhoto(Photo photo) => Try(() => Dialogs.Preview(photo));

    [RelayCommand]
    private void Import(GameCard? card) => Try(() =>
    {
        if (card == null)
        {
            card = Dialogs.SelectGame(Games);
            if (card == null) return;
        }
        var picker = new OpenFileDialog { Filter = Dialogs.Images, Multiselect = true };
        if (picker.ShowDialog() != true) return;
        foreach (var file in picker.FileNames)
        {
            var target = Path.Combine(_store.ImageFolder(card.Id), Guid.NewGuid().ToString("N") + Path.GetExtension(file));
            File.Copy(file, target);
            _store.AddPhoto(card.Id, target);
        }
        Album = "Все игры";
        StarsOnly = false;
        Reload();
    });

    [RelayCommand]
    private void OpenFolder() => Try(() => Process.Start(new ProcessStartInfo(DataFolder) { UseShellExecute = true }));
}
