using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GamerHub.UI.Services;
using GamerHub.UI.Helpers;
using System.Globalization;

namespace GamerHub.UI.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly JournalStore _store;
    private readonly IGameTrackerService _tracker;
    public Preferences Settings { get; }
    public string DataFolder => _store.Root;
    public DateTime? Started { get; private set; }
    public Guid? Running { get; private set; }
    public bool IsGameRunning => Started.HasValue;
    public string ActiveGameTitle => Featured?.Title ?? "";
    public string HeroLabel => IsGameRunning ? "●   СЕЙЧАС В ИГРЕ" : Featured?.Data.LastPlayedAt != null ? "ПОСЛЕДНЯЯ ИГРА" : "ИЗ БИБЛИОТЕКИ";
    public string ShelfTitle => "Мои игры";
    [ObservableProperty] private string _activeGameTimerText = "00:00:00";
    [ObservableProperty] private AppSection _selectedSection;
    [ObservableProperty] private string _scanMessage = "";
    [ObservableProperty] private string _query = "";
    [ObservableProperty] private string _filter = "Все игры";
    [ObservableProperty] private string _order = "Недавние";
    [ObservableProperty] private string _album = "Все игры";
    [ObservableProperty] private bool _starsOnly;
    [ObservableProperty] private DateTime _week = DateTime.Today.AddDays(-6);
    public string[] Orders { get; } = ["Недавние", "По названию", "По времени", "По оценке", "Новые"];
    public string[] Filters => ["Все игры", "♥ Избранное", .. GameCard.Statuses, "Скрытые",
        .. Games.Where(g => !string.IsNullOrWhiteSpace(g.Data.Collection)).Select(g => "• " + g.Data.Collection).Distinct().Order()];
    public string[] Albums => ["Все игры", .. Games.Select(g => g.Title).Distinct().Order()];
    private GameCard[] _all = [];
    public GameCard[] Games { get; private set; } = [];
    public GameCard? Featured { get; private set; }
    public GameCard? Selected { get; private set; }
    public Play[] History { get; private set; } = [];
    public Photo[] Photos { get; private set; } = [];
    public IEnumerable<GameCard> Shelf => Games.Length == 1 ? Games : Games.Where(g => g.Id != Featured?.Id).Take(8);
    public IEnumerable<Play> VisibleHistory => History.Where(p => !p.Game.Data.Hidden);
    public IEnumerable<Play> Recent => VisibleHistory.Take(6);
    public IEnumerable<Play> DetailHistory => History.Where(p => p.Game.Id == Selected?.Id);
    public IEnumerable<Photo> DetailPhotos => Photos.Where(p => p.Game.Id == Selected?.Id);
    public IEnumerable<Photo> Gallery => Photos.Where(p => !p.Game.Data.Hidden && (Album == "Все игры" || p.Game.Title == Album)
        && (!StarsOnly || p.Image.IsFavorite));
    public IEnumerable<GameCard> Library
    {
        get
        {
            var list = _all.Where(g => g.Data.Hidden == (Filter == "Скрытые")
                && g.Title.Contains(Query.Trim(), StringComparison.CurrentCultureIgnoreCase)
                && (Filter is "Все игры" or "Скрытые" || Filter == g.Status ||
                    (Filter == "♥ Избранное" && g.Data.IsFavorite) || Filter == "• " + g.Data.Collection));
            return Order switch
            {
                "По названию" => list.OrderBy(g => g.Title),
                "По времени" => list.OrderByDescending(g => g.Data.TotalPlayTimeSeconds),
                "По оценке" => list.OrderByDescending(g => g.Data.Score),
                "Новые" => list.OrderByDescending(g => g.Data.CreatedAt),
                _ => list
            };
        }
    }

    private static string Time(long seconds) => TextFormatters.FormatTimeSpan(TimeSpan.FromSeconds(seconds));
    public string Total => Time(Games.Sum(g => g.Data.TotalPlayTimeSeconds));
    public int Completed => Games.Count(g => g.Data.Status == Domain.Enums.GameStatus.Completed);
    public int SessionCount => Games.Sum(g => g.Data.TotalSessionsCount);
    public string Average => Time(Games.Sum(g => g.Data.TotalPlayTimeSeconds) / Math.Max(1, SessionCount));
    public string WeekLabel => $"{Week:dd.MM.yyyy}  —  {Week.AddDays(6):dd.MM.yyyy}";
    public string WeekTime => Time(Days.Sum(d => d.Seconds));
    public Bar[] Days
    {
        get
        {
            var entries = History.Where(p => !p.Game.Data.Hidden).ToArray();
            var values = Enumerable.Range(0, 7).Select(i => Activity.Seconds(entries, Week.AddDays(i))).ToArray();
            var max = values.Max();
            return values.Select((s, i) => new Bar(Week.AddDays(i).ToString("ddd  dd.MM", CultureInfo.GetCultureInfo("ru-RU")), s, max)).ToArray();
        }
    }
    public IEnumerable<Bar> Top => Games.Where(g => g.Data.TotalPlayTimeSeconds > 0)
        .OrderByDescending(g => g.Data.TotalPlayTimeSeconds).Take(10)
        .Select(g => new Bar(g.Title, g.Data.TotalPlayTimeSeconds, Games.Max(x => x.Data.TotalPlayTimeSeconds)));
    public string Title => SelectedSection switch
    {
        AppSection.Library => "Библиотека", AppSection.Settings => "Настройки",
        AppSection.Gallery => "Галерея", AppSection.Statistics => "Статистика",
        AppSection.Details => "Об игре", _ => "Главная"
    };

    public MainViewModel(IGameTrackerService tracker, JournalStore store, Preferences preferences)
    {
        _store = store;
        _tracker = tracker;
        Settings = preferences;
        tracker.GameChanged += (game, start) =>
        {
            Running = start.HasValue ? game?.Id : null;
            Started = start;
            Reload();
        };
        tracker.ScanStatus += message => ScanMessage = message;
        tracker.SessionFinished += id =>
        {
            if (Settings.Rate && History.FirstOrDefault(p => p.Entry.Id == id) is { } play)
                RatingRequested?.Invoke(play);
        };
        Reload();
    }

    public event Action<Play>? RatingRequested;
    public void Reload()
    {
        _all = _store.Read().Select(g => new GameCard(g)).ToArray();
        Games = _all.Where(g => !g.Data.Hidden).ToArray();
        Featured = Games.FirstOrDefault(g => g.Id == Running) ?? Games.FirstOrDefault();
        Selected = _all.FirstOrDefault(g => g.Id == Selected?.Id);
        History = _all.SelectMany(g => g.Data.Sessions.Select(s => new Play(g, s))).OrderByDescending(p => p.Entry.StartTime).ToArray();
        Photos = _all.SelectMany(g => g.Data.Screenshots.Select(s => new Photo(g, s))).OrderByDescending(p => p.Image.CreatedAt).ToArray();
        if (!Filters.Contains(Filter)) Filter = "Все игры";
        if (!Albums.Contains(Album)) Album = "Все игры";
        OnPropertyChanged(string.Empty);
    }

    partial void OnFilterChanged(string value) => OnPropertyChanged(nameof(Library));
    partial void OnOrderChanged(string value) => OnPropertyChanged(nameof(Library));
    partial void OnQueryChanged(string value) => OnPropertyChanged(nameof(Library));
    partial void OnAlbumChanged(string value) => OnPropertyChanged(nameof(Gallery));
    partial void OnStarsOnlyChanged(bool value) => OnPropertyChanged(nameof(Gallery));
    partial void OnSelectedSectionChanged(AppSection value) => OnPropertyChanged(nameof(Title));

    [RelayCommand]
    private void Navigate(AppSection section) => SelectedSection = section;

    [RelayCommand]
    private void ChangeWeek(string direction)
    {
        Week = direction == "-" ? Week.AddDays(-7) : new[] { Week.AddDays(7), DateTime.Today.AddDays(-6) }.Min();
        OnPropertyChanged(nameof(Days));
        OnPropertyChanged(nameof(WeekTime));
        OnPropertyChanged(nameof(WeekLabel));
    }

    [RelayCommand]
    private void Open(GameCard? game)
    {
        if (game == null) return;
        Selected = game;
        SelectedSection = AppSection.Details;
        OnPropertyChanged(nameof(Selected));
        OnPropertyChanged(nameof(DetailHistory));
        OnPropertyChanged(nameof(DetailPhotos));
    }

    [RelayCommand]
    private void RandomGame()
    {
        if (Games.Length > 0) Open(Games[Random.Shared.Next(Games.Length)]);
    }

    [RelayCommand]
    private void Scan()
    {
        ScanMessage = "Поиск запланирован…";
        _tracker.Refresh(true);
    }
}
