using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GamerHub.Domain.Enums;
using GamerHub.UI.Views;
using System.Windows;

namespace GamerHub.UI.ViewModels;

public sealed record StatusFolder(string Label, string Accent, string Glyph, int Count);

public partial class MainViewModel
{
    public IEnumerable<StatusFolder> Categories
    {
        get
        {
            foreach (var (value, color, icon) in new[]
            {
                (GameStatus.InProgress, "#46DFC7", "\uE768"),
                (GameStatus.Completed, "#B991FF", "\uE73E"),
                (GameStatus.NotStarted, "#79B9FF", "\uE8B7"),
                (GameStatus.Paused, "#FFC96F", "\uE769"),
                (GameStatus.Abandoned, "#F990A6", "\uE8BB")
            })
                yield return new StatusFolder(GameCard.Statuses[(int)value], color, icon,
                    Games.Count(game => game.Data.Status == value));
        }
    }

    [ObservableProperty] private string? _homeStatus = GameCard.Statuses[1];
    public IEnumerable<GameCard> StatusGames => Games.Where(game => game.Status == HomeStatus);
    partial void OnHomeStatusChanged(string? value)
    {
        OnPropertyChanged(nameof(StatusGames));
        OnPropertyChanged(nameof(HasShelf));
    }

    [RelayCommand]
    private void BrowseCategory(StatusFolder? category) => HomeStatus = category?.Label ?? GameCard.Statuses[1];

    public void ChangeStatus(GameCard card, string label) => Try(() =>
    {
        var index = Array.IndexOf(GameCard.Statuses, label);
        if (index < 0) return;
        _store.ChangeStatus(card.Id, (GameStatus)index);
        Reload();
    });

    [RelayCommand]
    private void ToggleInstallation(GameCard card) => Try(() =>
    {
        if (Running == card.Id) throw new InvalidOperationException(T("Сначала выйдите из игры.", "Exit the game first."));
        _store.MarkRemoved(card.Id, !card.Data.MarkedRemoved);
        _tracker.Refresh();
        Reload();
    });

    [RelayCommand]
    private void ChooseCover(GameCard? card) => Try(() =>
    {
        if (card == null) return;
        var picker = new CoverPicker(System.Windows.Application.Current.MainWindow, _covers, card.Title);
        if (picker.ShowDialog() != true || picker.SelectedUrl == null) return;
        _store.ChooseCover(card.Id, picker.SelectedUrl);
        Reload();
    });
}
