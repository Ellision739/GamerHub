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
    private readonly SteamGenres _genres;
    private Guid? _editing;
    private string _note = "";
    [ObservableProperty] private bool _noteDirty;
    private Func<string>? _readDraft;
    public void NoteChanged(Func<string> readDraft)
    {
        if (_editing == null) return;
        _readDraft = readDraft;
        NoteDirty = true;
    }
    public string Note
    {
        get => _note;
        set
        {
            if (_editing == null || !SetProperty(ref _note, value)) return;
            _readDraft = null;
            NoteDirty = true;
        }
    }

    public bool FlushNote()
    {
        if (!NoteDirty || _editing == null) return true;
        try
        {
            var value = _readDraft?.Invoke() ?? Note;
            _store.UpdateReview(_editing.Value, value);
            if (Selected?.Id == _editing) Selected.Data.Review = value;
            _note = value;
            _readDraft = null;
            NoteDirty = false;
            return true;
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(ex.Message, T("Не удалось сохранить заметку", "Unable to save note"));
            return false;
        }
    }
    private readonly IGameTrackerService _tracker;
    public Preferences Settings { get; }
    public string DataFolder => _store.Root;
    public DateTime? Started { get; private set; }
    public Guid? Running { get; private set; }
    public bool IsGameRunning => Started.HasValue;
    public string ActiveGameTitle => Featured?.Title ?? "";
    public string HeroLabel => IsGameRunning ? T("●   СЕЙЧАС В ИГРЕ", "●   NOW PLAYING") : _spotlight == null && Featured?.Data.LastPlayedAt != null && Featured == Games.FirstOrDefault() ? T("ПОСЛЕДНЯЯ ИГРА", "LAST PLAYED") : T("ИЗ БИБЛИОТЕКИ", "FROM YOUR LIBRARY");
    [ObservableProperty] private string _activeGameTimerText = "00:00:00";
    [ObservableProperty] private AppSection _selectedSection;
    [ObservableProperty] private string _scanMessage = "";
    [ObservableProperty] private string _query = "";
    [ObservableProperty] private string _filter = T("Все игры", "All games");
    [ObservableProperty] private string _order = T("Сначала установленные", "Installed first");
    [ObservableProperty] private Guid? _album;
    [ObservableProperty] private bool _favoritesFirst;
    [ObservableProperty] private string _genreFilter = T("Все жанры", "All genres");
    [ObservableProperty] private DateTime _week = DateTime.Today.AddDays(-6);
    public string[] Orders => [T("Сначала установленные", "Installed first"), T("Недавние", "Recent"), T("По названию", "Title"), T("По времени", "Playtime"), T("По оценке", "Rating"), T("Новые", "Newest"),
        .. Criteria.Select(c => CriterionOrder(c.Ru, c.En))];
    public string[] Filters => [T("Все игры", "All games"), T("♥ Избранное", "♥ Favorites"), T("Установленные", "Installed"), T("Удалённые", "Uninstalled"), .. GameCard.Statuses,
        .. Games.Where(g => !string.IsNullOrWhiteSpace(g.Data.Collection)).Select(g => "• " + g.Data.Collection).Distinct().Order()];
    public string[] AvailableGenres => SteamGenres.FilterOptions(Games
        .SelectMany(g => SteamGenres.Split(g.Data.Genre)).Select(SteamGenres.Display));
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
    public string AlbumTitle => CurrentAlbum?.Title ?? (ShowFolders ? T("Папки игр", "Game folders") : T("Все игры", "All games"));
    public bool InsideAlbum => Album.HasValue;
    public bool AtGalleryRoot => !InsideAlbum;
    public AlbumTarget? CurrentAlbum => _targets.FirstOrDefault(g => g.Id == Album);
    public AlbumTarget? SelectedAlbum => Selected == null ? null : AlbumTarget.From(Selected);
    [RelayCommand] private void ShowAlbum(AlbumFolder? folder) => Album = folder?.Owner.Id;
    private GameCard[] _all = [];
    public IEnumerable<GameCard> HiddenGames => _all.Where(g => g.Data.Hidden)
        .OrderBy(g => GameDiscovery.IsUtility(g.Title, g.Data.ExecutablePath)).ThenBy(g => g.Title);
    public GameCard[] Games { get; private set; } = [];
    public string CollectionLabel => $"{Games.Length} {TextFormatters.GetDeclension(Games.Length, T("игра", "game"), T("игры", "games"), T("игр", "games"))}";
    public string InstalledLabel => T("Установлено", "Installed") + $"  ·  {Games.Count(g => g.Installed)}";
    public GameCard? Featured { get; private set; }
    public GameCard? Selected { get; private set; }
    public Play[] History { get; private set; } = [];
    public Photo[] Photos { get; private set; } = [];
    public IEnumerable<Play> VisibleHistory => History.Where(p => !p.Game.Data.Hidden);
    public IEnumerable<Play> Recent => VisibleHistory.Take(6);
    public IEnumerable<Play> DetailHistory => History.Where(p => p.Game.Id == Selected?.Id);
    public IEnumerable<Photo> DetailPhotos => Photos.Where(p => p.Game.Id == Selected?.Id);
    public IEnumerable<GameCard> Library
    {
        get
        {
            var search = new CollectionSearch(Query);
            var list = Games.Where(g => (GenreFilter == T("Все жанры", "All genres") || (GenreFilter == T("Без жанра", "No genre") && string.IsNullOrWhiteSpace(g.Data.Genre))
                    || SteamGenres.Split(g.Data.Genre).Select(SteamGenres.Display).Contains(GenreFilter, StringComparer.OrdinalIgnoreCase))
                && search.Matches(g.Title)
                && (Filter == T("Все игры", "All games") || Filter == g.Status ||
                    (Filter == T("Установленные", "Installed") && g.Installed) || (Filter == T("Удалённые", "Uninstalled") && !g.Installed) ||
                    (Filter == T("♥ Избранное", "♥ Favorites") && g.Data.IsFavorite) || Filter == "• " + g.Data.Collection));
            if (OrderedCriterion is { } key) return list.OrderByDescending(g => g.RatingFor(key));
            return Order switch
            {
                var order when order == T("Сначала установленные", "Installed first") => list.OrderByDescending(g => g.Installed),
                var order when order == T("По названию", "Title") => list.OrderBy(g => g.Title),
                var order when order == T("По времени", "Playtime") => list.OrderByDescending(g => g.Data.TotalPlayTimeSeconds),
                var order when order == T("По оценке", "Rating") => list.OrderByDescending(g => g.ReviewAverage),
                var order when order == T("Новые", "Newest") => list.OrderByDescending(g => g.Data.CreatedAt),
                _ => list
            };
        }
    }

    private static string Time(long seconds) => TextFormatters.FormatTimeSpan(TimeSpan.FromSeconds(seconds));
    public string Total => Time(PlayedGames().Sum(g => g.Seconds));
    public int Completed => PlayedGames().Count(g => g.Game.Data.Status == Domain.Enums.GameStatus.Completed);
    public int SessionCount => AllTime ? Games.Sum(g => g.Data.TotalSessionsCount) : PeriodHistory.Count;
    public string Average => Time(PlayedGames().Sum(g => g.Seconds) / Math.Max(1, SessionCount));
    public string WeekLabel => $"{Week:dd.MM.yyyy}  —  {Week.AddDays(6):dd.MM.yyyy}";
    public string WeekTime => Time(Days.Sum(d => d.Seconds));
    public Bar[] Days => WeekBars(Week);
    private DateTime? _homeDay;
    private DateTime HomeDay => _homeDay ?? DateTime.Today;
    public string DayTitle => HomeDay == DateTime.Today ? T("Сегодня", "Today") : HomeDay.ToString("d MMM yyyy", Locale.Culture);
    public bool CanAdvanceDay => HomeDay < DateTime.Today;
    public Bar[] DayGames => DailyBreakdown(VisibleHistory, HomeDay);
    public string DayTime => Time(DayGames.Sum(item => item.Seconds));

    [RelayCommand]
    private void ChangeDay(string direction)
    {
        var next = HomeDay.AddDays(direction == "-" ? -1 : 1);
        _homeDay = next < DateTime.Today ? next : null;
        RefreshDay();
    }

    public static Bar[] DailyBreakdown(IEnumerable<Play> entries, DateTime day)
    {
        var games = entries.GroupBy(p => p.Game.Id)
            .Select(g => (g.First().Game.Title, Seconds: Activity.Seconds(g, day)))
            .Where(item => item.Seconds > 0).OrderByDescending(item => item.Seconds).ToArray();
        var total = games.Sum(g => g.Seconds);
        return games.Select(g => new Bar(g.Title, g.Seconds, total)).ToArray();
    }

    public void RefreshDay()
    {
        OnPropertyChanged(nameof(DayGames));
        OnPropertyChanged(nameof(DayTime));
        OnPropertyChanged(nameof(DayTitle));
        OnPropertyChanged(nameof(CanAdvanceDay));
    }
    private Bar[] WeekBars(DateTime first)
    {
        var entries = VisibleHistory.ToArray();
        var values = Enumerable.Range(0, 7).Select(i => Activity.Seconds(entries, first.AddDays(i))).ToArray();
        var max = values.Max();
        return values.Select((s, i) => new Bar(first.AddDays(i).ToString("ddd  dd.MM", Locale.Culture), s, max)).ToArray();
    }
    public IEnumerable<Bar> Top
    {
        get
        {
            var games = PlayedGames().Where(g => g.Seconds > 0).OrderByDescending(g => g.Seconds).Take(10).ToArray();
            return games.Select(g => new Bar(g.Game.Title, g.Seconds, games[0].Seconds));
        }
    }
    public string Title => SelectedSection switch
    {
        AppSection.Library => T("Библиотека", "Library"), AppSection.Settings => T("Настройки", "Settings"),
        AppSection.Gallery => T("Галерея", "Gallery"), AppSection.Statistics => T("Статистика", "Statistics"),
        AppSection.Tiers => T("Тир-листы", "Tier lists"), AppSection.Details => T("Об игре", "Game details"), _ => T("Главная", "Home")
    };

    public MainViewModel(IGameTrackerService tracker, JournalStore store, Preferences preferences, SteamGridDbService covers, SteamGenres genres)
    {
        _store = store;
        _covers = covers;
        _genres = genres;
        Lists = TierFile.Read();
        _favoritesFirst = preferences.FavoritesFirst;
        _tracker = tracker;
        Settings = preferences;
        ApplyLanguage();
        tracker.GameChanged += (game, start) =>
        {
            if (start.HasValue) _spotlight = null;
            Running = start.HasValue ? game?.Id : null;
            Started = start;
            Reload();
        };
        tracker.SessionSaved += (id, game, end) =>
        {
            // Checkpoints only affect elapsed time, not the library or photo collections.
            var play = History.FirstOrDefault(p => p.Entry.Id == id);
            play?.UpdateTime(end, game.TotalPlayTimeSeconds);
            _periodEntries = null;
            OnPropertyChanged(nameof(HeroInfo));
            RefreshDay();
            if (SelectedSection == AppSection.Statistics)
            {
                foreach (var name in new[] { nameof(Total), nameof(Average), nameof(WeekTime), nameof(Days),
                    nameof(WeeklyTrend), nameof(HasWeeklyTime), nameof(GenreShares), nameof(FavoriteGenre),
                    nameof(Leaders), nameof(PeriodBars), nameof(BreakdownTime), nameof(Calendar) })
                    OnPropertyChanged(name);
            }
            if (Order == T("По времени", "Playtime")) OnPropertyChanged(nameof(Library));
        };
        tracker.ScanStatus += message => ScanMessage = message;
        tracker.SessionFinished += id =>
        {
            if (Settings.Rate && History.FirstOrDefault(p => p.Entry.Id == id) is { } play)
                RatingRequested?.Invoke(play);
        };
        Reload();
    }

    public void ApplyLanguage()
    {
        Locale.Apply(Settings.Language);
        Filter = T("Все игры", "All games");
        GenreFilter = T("Все жанры", "All genres");
        Order = T("Сначала установленные", "Installed first");
        HomeStatus = GameCard.Statuses[1];
        OnPropertyChanged(string.Empty);
    }

    public event Action<Play>? RatingRequested;
    public void Reload()
    {
        _all = _store.Read().Select(g => new GameCard(g, SteamGridDbService.CachePath(_store.Root, g.CoverUrl))
        {
            IsRunning = g.Id == Running
        }).ToArray();
        RebuildViews();
    }

    internal bool ContainsGame(GameCard card) => _all.Contains(card);

    private void RebuildViews()
    {
        Games = _all.Where(g => !g.Data.Hidden).ToArray();
        UpdateBadges();
        Featured = Games.FirstOrDefault(g => g.Id == (Running ?? _spotlight)) ?? Games.FirstOrDefault(g => g.Installed) ?? Games.FirstOrDefault();
        Selected = _all.FirstOrDefault(g => g.Id == Selected?.Id);
        _periodEntries = null;
        History = _all.SelectMany(g => g.Data.Sessions.Select(s => new Play(g, s))).OrderByDescending(p => p.Entry.StartTime).ToArray();
        var folders = _store.ReadFolders();
        // Keep legacy captures from excluded utilities accessible.
        _targets = [.. _all.Where(g => !g.Data.Hidden || GameDiscovery.IsUtility(g.Title, g.Data.ExecutablePath)).Select(AlbumTarget.From), .. folders.Select(f => new AlbumTarget(f.Id, f.Name, Standalone: true, IsFavorite: f.IsFavorite, Picture: f.Screenshots.Where(s => !s.FilePath.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase)).MaxBy(p => p.CreatedAt)?.FilePath))];
        _created = [.. _all.Where(g => g.Data.HasAlbum).Select(g => g.Id), .. folders.Select(f => f.Id)];
        var owners = _targets.ToDictionary(t => t.Id);
        Photos = _all.Where(g => owners.ContainsKey(g.Id)).SelectMany(g => g.Data.Screenshots.Select(s => new Photo(owners[g.Id], s)))
            .Concat(folders.SelectMany(f => f.Screenshots.Select(s => new Photo(owners[f.Id], s))))
            .OrderByDescending(p => p.Image.CreatedAt).ToArray();
        if (!AvailableGenres.Contains(GenreFilter)) GenreFilter = T("Все жанры", "All genres");
        if (!Filters.Contains(Filter)) Filter = T("Все игры", "All games");
        if (CurrentAlbum == null) Album = null;
        OnPropertyChanged(string.Empty);
    }

    partial void OnGenreFilterChanged(string value) => RefreshFilters();
    partial void OnFilterChanged(string value) => RefreshFilters();
    partial void OnOrderChanged(string value)
    {
        UpdateBadges();
        OnPropertyChanged(nameof(Library));
    }
    partial void OnQueryChanged(string value) => RefreshFilters();
    partial void OnAlbumChanged(Guid? value)
    {
        GalleryQuery = InsideAlbum ? "" : _folderQuery;
        MediaMode = MediaFilter.Overview;
        RefreshGallery();
        OnPropertyChanged(nameof(CurrentAlbum));
        OnPropertyChanged(nameof(HasAlbumGame));
        OnPropertyChanged(nameof(InsideAlbum));
        OnPropertyChanged(nameof(AtGalleryRoot));
    }
    partial void OnFavoritesFirstChanged(bool value)
    {
        Settings.FavoritesFirst = value;
        Try(() => Settings.Save(DataFolder));
        OnPropertyChanged(nameof(Gallery));
        OnPropertyChanged(nameof(VisibleAlbums));
        OnPropertyChanged(nameof(Albums));
        OnPropertyChanged(nameof(GalleryEmpty));
    }
    partial void OnSelectedSectionChanged(AppSection value)
    {
        if (value != AppSection.Details && FlushNote()) _editing = null;
        if (value != AppSection.Gallery)
        {
            UpdateFolderQuery("");
            Album = null;
            MediaMode = MediaFilter.Overview;
            GalleryQuery = "";
        }
        if (value != AppSection.Tiers) ActiveList = null;
        if (value == AppSection.Home && !_restoringHome)
        {
            HomeStatus = GameCard.Statuses[1];
            _homeDay = null;
            RefreshDay();
        }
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
        OnPropertyChanged(nameof(PeriodBars));
        OnPropertyChanged(nameof(BreakdownTitle));
        OnPropertyChanged(nameof(BreakdownTime));
        OnPropertyChanged(nameof(WeeklyTrend));
        OnPropertyChanged(nameof(HasWeeklyTime));
    }

    [RelayCommand]
    private void Open(GameCard? game)
    {
        if (game == null || !FlushNote()) return;
        RememberOrigin();
        Selected = game;
        _editing = game.Id;
        _note = game.Data.Review ?? "";
        NoteDirty = false;
        OnPropertyChanged(nameof(Note));
        RefreshReview();
        SelectedSection = AppSection.Details;
        OnPropertyChanged(nameof(Selected));
        OnPropertyChanged(nameof(SelectedAlbum));
        OnPropertyChanged(nameof(CanPlaySelected));
        OnPropertyChanged(nameof(DetailPlayLabel));
        OnPropertyChanged(nameof(DetailHistory));
        OnPropertyChanged(nameof(DetailPhotos));
        OnPropertyChanged(nameof(DetailPreview));
        OnPropertyChanged(nameof(AlbumLink));
        OnPropertyChanged(nameof(HasDetailMedia));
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
        ScanMessage = T("Поиск запланирован…", "Scan scheduled…");
        _tracker.Refresh(true);
    }
}
