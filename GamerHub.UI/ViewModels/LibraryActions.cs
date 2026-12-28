using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GamerHub.Domain.Enums;
using GamerHub.UI.Views;
using System.Windows;

namespace GamerHub.UI.ViewModels;

public sealed record StatusFolder(string Label, string Accent, string Glyph, int Count, bool Active);

public record StatusChoice(GameStatus? Value, string Label, string Accent, bool Active);

public partial class MainViewModel
{
    private static readonly (GameStatus Status, string Icon)[] StatusSequence =
    [
        (GameStatus.InProgress, "\uE768"),
        (GameStatus.Completed, "\uE73E"),
        (GameStatus.NotStarted, "\uE8B7"),
        (GameStatus.Paused, "\uE769"),
        (GameStatus.Abandoned, "\uE8BB")
    ];
    private readonly HashSet<GameStatus> _selectedStatuses = [];

    public IEnumerable<StatusChoice> StatusChoices
    {
        get
        {
            yield return new(null, T("Все статусы", "All statuses"), "#C8AAFF", _selectedStatuses.Count == 0);
            foreach (var (status, _) in StatusSequence)
                yield return new(status, GameCard.Statuses[(int)status], GameCard.StatusPalette[(int)status],
                    _selectedStatuses.Contains(status));
        }
    }

    [RelayCommand]
    private void ToggleStatus(GameStatus? status)
    {
        if (status is not { } value) _selectedStatuses.Clear();
        else if (!_selectedStatuses.Add(value)) _selectedStatuses.Remove(value);
        OnPropertyChanged(nameof(StatusChoices));
        RefreshFilters();
    }

    public IEnumerable<StatusFolder> Categories
    {
        get
        {
            foreach (var (value, icon) in StatusSequence)
                yield return new StatusFolder(GameCard.Statuses[(int)value], GameCard.StatusPalette[(int)value], icon,
                    Games.Count(game => game.Data.Status == value), HomeStatus == GameCard.Statuses[(int)value]);
        }
    }

    [ObservableProperty] private string? _homeStatus = GameCard.Statuses[1];
    public IEnumerable<GameCard> StatusGames => Games.Where(game => game.Status == HomeStatus);
    partial void OnHomeStatusChanged(string? value)
    {
        OnPropertyChanged(nameof(StatusGames));
        OnPropertyChanged(nameof(Categories));
        OnPropertyChanged(nameof(EmptyShelf));
        OnPropertyChanged(nameof(HasSuggestions));
    }

    private Guid? _spotlight;
    private GameCard[] Carousel => Games.OrderByDescending(g => g.Installed).ToArray();
    public IEnumerable<GameCard> Suggestions => Carousel.Where(g => g.Data.Status == GameStatus.NotStarted && g.Installed).Take(3);
    public bool HasSuggestions => HomeStatus == GameCard.Statuses[1] && !StatusGames.Any() && Suggestions.Any();
    public string EmptyShelf => HasSuggestions ? T("Что начнём?", "What’s next?") : T("Здесь пока нет игр", "No games here yet");
    public bool CanCycle => !IsGameRunning && Games.Length > 1;
    public string HeroCount => $"{Array.FindIndex(Carousel, g => g.Id == Featured?.Id) + 1:00}   /   {Games.Length:00}";
    public string HeroInfo => Featured?.Data.LastPlayedAt != null ? Featured.Summary :
        (string.IsNullOrEmpty(Featured?.Genres) ? Featured?.Status ?? "" : Featured.Genres);
    private GameCard? Neighbor(int step)
    {
        var cards = Carousel;
        var index = Array.FindIndex(cards, g => g.Id == Featured?.Id);
        return cards.Length > Math.Abs(step) ? cards[(index + step + cards.Length) % cards.Length] : null;
    }
    public GameCard? NextPoster => Neighbor(1);
    public GameCard? LastPoster => Neighbor(2);

    [RelayCommand]
    private void CycleGame(string direction)
    {
        if (!CanCycle || Neighbor(direction == "-" ? -1 : 1) is not { } game) return;
        _spotlight = game.Id;
        Featured = game;
        OnPropertyChanged(nameof(Featured));
        OnPropertyChanged(nameof(NextPoster));
        OnPropertyChanged(nameof(LastPoster));
        OnPropertyChanged(nameof(HeroLabel));
        OnPropertyChanged(nameof(HeroInfo));
        OnPropertyChanged(nameof(HeroCount));
    }

    [RelayCommand]
    private void BrowseCategory(StatusFolder? category) => HomeStatus = category?.Label ?? GameCard.Statuses[1];

    public void ChangeStatus(GameCard card, string label) => Try(() =>
    {
        var index = Array.IndexOf(GameCard.Statuses, label);
        if (index < 0 || card.Data.Status == (GameStatus)index) return;
        _store.ChangeStatus(card.Id, (GameStatus)index);
        card.SetStatus((GameStatus)index);
        OnPropertyChanged(nameof(Suggestions));
        if (_selectedStatuses.Count != 0 || Order == StatusOrder) RefreshFilters();
        OnPropertyChanged(nameof(Categories));
        OnPropertyChanged(nameof(StatusGames));
        OnPropertyChanged(nameof(HasSuggestions));
        OnPropertyChanged(nameof(EmptyShelf));
        OnPropertyChanged(nameof(Completed));
        OnPropertyChanged(nameof(HeroInfo));
    });

    [RelayCommand]
    private void ToggleInstallation(GameCard card) => Try(() =>
    {
        if (Running == card.Id) throw new InvalidOperationException(T("Сначала выйдите из игры.", "Exit the game first."));
        if (!card.HasFiles)
        {
            var path = Dialogs.PickExe();
            if (path == null) return;
            if (_all.Any(g => g.Id != card.Id && g.Data.ExecutablePath.Equals(path, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException(T("Этот файл уже связан с другой игрой.", "This file is already linked to another game."));
            _store.LinkInstallation(card.Id, card.Data.ExecutablePath, path, null);
        }
        else _store.MarkRemoved(card.Id, !card.Data.MarkedRemoved);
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
