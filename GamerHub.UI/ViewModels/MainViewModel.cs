using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GamerHub.UI.Services;
using GamerHub.UI.Helpers;
using System.Globalization;

namespace GamerHub.UI.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly JournalStore _store;
    private readonly SteamGridDbService _covers;
    private readonly IGameTrackerService _tracker;
    public Preferences Settings { get; }
    public string DataFolder => _store.Root;
    public DateTime? Started { get; private set; }
    public Guid? Running { get; private set; }
    public bool IsGameRunning => Started.HasValue;
    public string ActiveGameTitle => Featured?.Title ?? "";
    public string HeroLabel => IsGameRunning ? "●   СЕЙЧАС В ИГРЕ" : Featured?.Data.LastPlayedAt != null ? "ПОСЛЕДНЯЯ ИГРА" : "ИЗ БИБЛИОТЕКИ";
    public string ShelfTitle => "Вернуться к игре";
    public bool HasShelf => HomeStatus == null && Shelf.Any();
    [ObservableProperty] private string _activeGameTimerText = "00:00:00";
    [ObservableProperty] private AppSection _selectedSection;
    [ObservableProperty] private string _scanMessage = "";
    [ObservableProperty] private string _query = "";
    [ObservableProperty] private string _filter = "Все игры";
    [ObservableProperty] private string _order = "Недавние";
    [ObservableProperty] private Guid? _album;
    [ObservableProperty] private bool _favoritesFirst;
    [ObservableProperty] private string _genreFilter = "Все жанры";
    [ObservableProperty] private DateTime _week = DateTime.Today.AddDays(-6);
    public string[] Orders { get; } = ["Недавние", "По названию", "По времени", "По оценке", "Новые"];
    public string[] Filters => ["Все игры", "♥ Избранное", "Установленные", "Удалённые", .. GameCard.Statuses, "Скрытые",
        .. Games.Where(g => !string.IsNullOrWhiteSpace(g.Data.Collection)).Select(g => "• " + g.Data.Collection).Distinct().Order()];
    public string[] AvailableGenres => ["Все жанры", "Без жанра", .. Games.Where(g => !string.IsNullOrWhiteSpace(g.Data.Genre))
        .Select(g => g.Data.Genre!).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.CurrentCultureIgnoreCase)];
    private AlbumTarget[] _targets = [];
    private HashSet<Guid> _created = [];
    public IEnumerable<AlbumFolder> Albums
    {
        get
        {
            var shots = Photos.ToLookup(p => p.Game.Id);
            return _targets.Where(t => shots.Contains(t.Id) || _created.Contains(t.Id))
                .Select(t => new AlbumFolder(t, shots[t.Id].FirstOrDefault(), shots[t.Id].Count()))
                .OrderByDescending(a => FavoritesFirst && a.IsFavorite).ThenByDescending(a => a.Preview?.Image.CreatedAt).ThenBy(a => a.Label);
        }
    }
    public AlbumTarget? CurrentAlbum => _targets.FirstOrDefault(g => g.Id == Album);
    public AlbumTarget? SelectedAlbum => Selected == null ? null : AlbumTarget.From(Selected);
    public string GalleryEmpty => "Папка пуста. Добавьте снимки или импортируйте папку.";
    [RelayCommand] private void ShowAlbum(AlbumFolder? folder) => Album = folder?.Owner.Id;
    private GameCard[] _all = [];
    public GameCard[] Games { get; private set; } = [];
    public GameCard? Featured { get; private set; }
    public GameCard? Selected { get; private set; }
    public Play[] History { get; private set; } = [];
    public Photo[] Photos { get; private set; } = [];
    public IEnumerable<GameCard> Shelf => Games.Where(g => g.Id != Featured?.Id && g.Data.LastPlayedAt != null).Take(6);
    public IEnumerable<Play> VisibleHistory => History.Where(p => !p.Game.Data.Hidden);
    public IEnumerable<Play> Recent => VisibleHistory.Take(6);
    public IEnumerable<Play> DetailHistory => History.Where(p => p.Game.Id == Selected?.Id);
    public IEnumerable<Photo> DetailPhotos => Photos.Where(p => p.Game.Id == Selected?.Id);
    public IEnumerable<Photo> Gallery => Photos.Where(p => p.Game.Id == Album)
        .OrderByDescending(p => FavoritesFirst && p.IsFavorite);
    public IEnumerable<GameCard> Library
    {
        get
        {
            var list = _all.Where(g => g.Data.Hidden == (Filter == "Скрытые")
                && (GenreFilter == "Все жанры" || (GenreFilter == "Без жанра" && string.IsNullOrWhiteSpace(g.Data.Genre))
                    || string.Equals(GenreFilter, g.Data.Genre, StringComparison.OrdinalIgnoreCase))
                && g.Title.Contains(Query.Trim(), StringComparison.CurrentCultureIgnoreCase)
                && (Filter is "Все игры" or "Скрытые" || Filter == g.Status ||
                    (Filter == "Установленные" && g.Installed) || (Filter == "Удалённые" && g.Data.MarkedRemoved) ||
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
    public Bar[] Days => WeekBars(Week);
    public Bar[] LastWeek => WeekBars(DateTime.Today.AddDays(-6));
    public string LastWeekTime => Time(LastWeek.Sum(d => d.Seconds));
    private Bar[] WeekBars(DateTime first)
    {
        var entries = VisibleHistory.ToArray();
        var values = Enumerable.Range(0, 7).Select(i => Activity.Seconds(entries, first.AddDays(i))).ToArray();
        var max = values.Max();
        return values.Select((s, i) => new Bar(first.AddDays(i).ToString("ddd  dd.MM", CultureInfo.GetCultureInfo("ru-RU")), s, max)).ToArray();
    }
    public IEnumerable<Bar> Top => Games.Where(g => g.Data.TotalPlayTimeSeconds > 0)
        .OrderByDescending(g => g.Data.TotalPlayTimeSeconds).Take(10)
        .Select(g => new Bar(g.Title, g.Data.TotalPlayTimeSeconds, Games.Max(x => x.Data.TotalPlayTimeSeconds)));
    public string Title => SelectedSection switch
    {
        AppSection.Library => "Библиотека", AppSection.Settings => "Настройки",
        AppSection.Gallery => "Галерея", AppSection.Statistics => "Статистика",
        AppSection.Tiers => "Тир-листы", AppSection.Details => "Об игре", _ => "Главная"
    };

    public MainViewModel(IGameTrackerService tracker, JournalStore store, Preferences preferences, SteamGridDbService covers)
    {
        _store = store;
        _covers = covers;
        Lists = TierFile.Read();
        _favoritesFirst = preferences.FavoritesFirst;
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
        _all = _store.Read().Select(g => new GameCard(g, SteamGridDbService.CachePath(_store.Root, g.CoverUrl))).ToArray();
        Games = _all.Where(g => !g.Data.Hidden).ToArray();
        Featured = Games.FirstOrDefault(g => g.Id == Running) ?? Games.FirstOrDefault(g => !g.Data.MarkedRemoved) ?? Games.FirstOrDefault();
        Selected = _all.FirstOrDefault(g => g.Id == Selected?.Id);
        History = _all.SelectMany(g => g.Data.Sessions.Select(s => new Play(g, s))).OrderByDescending(p => p.Entry.StartTime).ToArray();
        var folders = _store.ReadFolders();
        _targets = [.. _all.Select(AlbumTarget.From), .. folders.Select(f => new AlbumTarget(f.Id, f.Name, Standalone: true, IsFavorite: f.IsFavorite, Picture: f.Screenshots.MaxBy(p => p.CreatedAt)?.FilePath))];
        _created = [.. _all.Where(g => g.Data.HasAlbum).Select(g => g.Id), .. folders.Select(f => f.Id)];
        var owners = _targets.ToDictionary(t => t.Id);
        Photos = _all.SelectMany(g => g.Data.Screenshots.Select(s => new Photo(owners[g.Id], s)))
            .Concat(folders.SelectMany(f => f.Screenshots.Select(s => new Photo(owners[f.Id], s))))
            .OrderByDescending(p => p.Image.CreatedAt).ToArray();
        if (!AvailableGenres.Contains(GenreFilter)) GenreFilter = "Все жанры";
        if (!Filters.Contains(Filter)) Filter = "Все игры";
        if (CurrentAlbum == null) Album = null;
        OnPropertyChanged(string.Empty);
    }

    partial void OnGenreFilterChanged(string value) => OnPropertyChanged(nameof(Library));
    partial void OnFilterChanged(string value) => OnPropertyChanged(nameof(Library));
    partial void OnOrderChanged(string value) => OnPropertyChanged(nameof(Library));
    partial void OnQueryChanged(string value) => OnPropertyChanged(nameof(Library));
    partial void OnAlbumChanged(Guid? value)
    {
        OnPropertyChanged(nameof(Gallery));
        OnPropertyChanged(nameof(CurrentAlbum));
    }
    partial void OnFavoritesFirstChanged(bool value)
    {
        Settings.FavoritesFirst = value;
        Try(() => Settings.Save(DataFolder));
        OnPropertyChanged(nameof(Gallery));
        OnPropertyChanged(nameof(Albums));
        OnPropertyChanged(nameof(GalleryEmpty));
    }
    partial void OnSelectedSectionChanged(AppSection value)
    {
        if (value != AppSection.Gallery) Album = null;
        if (value != AppSection.Tiers) ActiveList = null;
        if (value != AppSection.Home) HomeStatus = null;
        OnPropertyChanged(nameof(Title));
    }

    [RelayCommand]
    private void Navigate(AppSection section) => SelectedSection = section;

    [RelayCommand]
    private void ChangeWeek(string direction)
    {
        Week = direction == "-" ? Week.AddDays(-7) : new[] { Week.AddDays(7), DateTime.Today.AddDays(-6) }.Min();
        OnPropertyChanged(nameof(Days));
        OnPropertyChanged(nameof(WeekTime));
        OnPropertyChanged(nameof(WeekLabel));
        OnPropertyChanged(nameof(WeeklyTrend));
        OnPropertyChanged(nameof(HasWeeklyTime));
    }

    [RelayCommand]
    private void Open(GameCard? game)
    {
        if (game == null) return;
        Selected = game;
        SelectedSection = AppSection.Details;
        OnPropertyChanged(nameof(Selected));
        OnPropertyChanged(nameof(SelectedAlbum));
        OnPropertyChanged(nameof(DetailHistory));
        OnPropertyChanged(nameof(DetailPhotos));
    }

    [RelayCommand]
    private void RandomGame()
    {
        var visible = Library.ToArray();
        if (visible.Length > 0) Open(visible[Random.Shared.Next(visible.Length)]);
    }

    [RelayCommand]
    private void Scan()
    {
        ScanMessage = "Поиск запланирован…";
        _tracker.Refresh(true);
    }
}
