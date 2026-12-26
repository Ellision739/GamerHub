using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Globalization;
using GamerHub.UI.Services;

namespace GamerHub.UI.ViewModels;

public record ChartItem(string Label, long Seconds, string Color, double Height = 0)
{
    public string Time => Helpers.TextFormatters.FormatTimeSpan(TimeSpan.FromSeconds(Seconds));
    public string Hint => $"{Label} · {Time}";
}

public record MoodDay(string Number, string Face, string Color, string Hint, bool Today);
public record Column(string Label, int Value, int Peak)
{
    public double Height => Peak == 0 ? 2 : Math.Max(2, 78d * Value / Peak);
}

public partial class MainViewModel
{
    private static readonly string[] ChartColors = ["#BB8BFF", "#FF5786", "#E77AF7", "#FF8D42", "#ADE052", "#59C4FF"];
    public string[] Periods => [T("Всё время", "All time"), T("Сегодня", "Today"), T("3 дня", "3 days"), T("Неделя", "Week"), T("Месяц", "Month"), T("3 месяца", "3 months"), T("6 месяцев", "6 months"), T("Год", "Year")];
    [ObservableProperty] private int _period;
    partial void OnPeriodChanged(int value)
    {
        if (value < 0) return;
        _periodEntries = null;
        _historyPage = 0;
        OnPropertyChanged(string.Empty);
    }
    private DateTime Until => DateTime.Today.AddDays(1);
    public DateTime Since => Period switch
    {
        1 => DateTime.Today, 2 => Until.AddDays(-3), 3 => Until.AddDays(-7),
        4 => Until.AddMonths(-1), 5 => Until.AddMonths(-3), 6 => Until.AddMonths(-6),
        7 => Until.AddYears(-1), _ => DateTime.MinValue
    };
    public bool AllTime => Period <= 0;
    public string RangeTitle
    {
        get
        {
            var first = AllTime ? VisibleHistory.Select(p => p.Entry.StartTime.ToLocalTime().Date)
                .DefaultIfEmpty(DateTime.Today).Min() : Since;
            return first == DateTime.Today ? $"{first:dd.MM.yyyy}" : $"{first:dd.MM.yyyy} — {DateTime.Today:dd.MM.yyyy}";
        }
    }

    public Bar[] PeriodBars
    {
        get
        {
            if (AllTime) return Days;
            var trend = WeeklyTrend;
            var peak = trend.Max(item => item.Seconds);
            return trend.Select(item => new Bar(item.Label, item.Seconds, peak)).ToArray();
        }
    }
    public string BreakdownTitle => AllTime ? WeekLabel : RangeTitle;
    public string BreakdownTime => AllTime ? WeekTime : Total;
    private Play[]? _periodEntries;
    private DateTime _historyDate;

    // Charts and the pager share one snapshot until the period, day or session data changes.
    public IReadOnlyList<Play> PeriodHistory
    {
        get
        {
            var today = DateTime.Today;
            if (_periodEntries != null && today == _historyDate) return _periodEntries;
            _historyDate = today;
            if (AllTime) return _periodEntries = VisibleHistory.ToArray();
            var start = Since.ToUniversalTime();
            var end = Until.ToUniversalTime();
            return _periodEntries = VisibleHistory.Where(p => p.Entry.EndTime > start && p.Entry.StartTime < end).ToArray();
        }
    }

    private const int SessionsPerPage = 3;
    private int _historyPage;
    private int HistoryPageCount => (PeriodHistory.Count + SessionsPerPage - 1) / SessionsPerPage;
    private int CurrentPage => Math.Clamp(_historyPage, 0, Math.Max(0, HistoryPageCount - 1));
    public IEnumerable<Play> PagedHistory => PeriodHistory.Skip(CurrentPage * SessionsPerPage).Take(SessionsPerPage);
    public bool HasHistoryPages => HistoryPageCount > 1;
    public string HistoryPageLabel => $"{CurrentPage + 1} / {Math.Max(1, HistoryPageCount)}";
    public bool HasNewerSessions => CurrentPage > 0;
    public bool HasOlderSessions => CurrentPage + 1 < HistoryPageCount;

    [RelayCommand] private void NewerSessions() => MoveHistory(-1);
    [RelayCommand] private void OlderSessions() => MoveHistory(1);

    private void MoveHistory(int delta)
    {
        _historyPage = Math.Clamp(CurrentPage + delta, 0, Math.Max(0, HistoryPageCount - 1));
        OnPropertyChanged(nameof(PagedHistory));
        OnPropertyChanged(nameof(HistoryPageLabel));
        OnPropertyChanged(nameof(HasNewerSessions));
        OnPropertyChanged(nameof(HasOlderSessions));
    }

    private IEnumerable<(GameCard Game, long Seconds)> PlayedGames()
    {
        if (AllTime) return Games.Select(g => (g, g.Data.TotalPlayTimeSeconds));
        return PeriodHistory.GroupBy(p => p.Game.Id).Select(g => (g.First().Game, Activity.Between(g, Since, Until)));
    }
    public string MeanScore => PlayedGames()
        .Select(g => g.Game.Data.Score is { } score ? Math.Min(10d, score) : (double?)null)
        .Average() is { } mean ? $"{mean.ToString("0.0", Locale.Culture)} / 10" : "—";
    public string FavoriteGenre => Genres().FirstOrDefault(g => g.Label != T("Без жанра", "No genre"))?.Label ?? "—";
    private IEnumerable<ChartItem> Genres() => PlayedGames().Where(g => g.Seconds > 0)
        .SelectMany(g =>
        {
            var names = SteamGenres.Split(g.Game.Data.Genre);
            if (names.Length == 0) names = [T("Без жанра", "No genre")];
            return names.Select((n, i) => (Name: SteamGenres.Display(n), Seconds: g.Seconds / names.Length + (i < g.Seconds % names.Length ? 1 : 0)));
        })
        .GroupBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
        .Select(group => new ChartItem(group.Key, group.Sum(g => g.Seconds), ""))
        .OrderByDescending(item => item.Seconds);
    public ChartItem[] GenreShares
    {
        get
        {
            var groups = Genres().ToList();
            if (groups.Count > ChartColors.Length)
                groups = [.. groups.Take(5), new(T("Другие", "Other"), groups.Skip(5).Sum(g => g.Seconds), "")];
            return groups.Select((item, i) => item with { Color = item.Label == T("Без жанра", "No genre") ? "#8996AC" : ChartColors[i] }).ToArray();
        }
    }

    public ChartItem[] Leaders => Top.Take(5).Select((b, i) =>
        new ChartItem(b.Label, b.Seconds, ChartColors[i], Math.Max(2, 1.24 * b.Percent))).ToArray();
    public bool HasWeeklyTime => WeeklyTrend.Any(p => p.Seconds > 0);

    public ChartItem[] WeeklyTrend
    {
        get
        {
            var plays = PeriodHistory.ToArray();
            if (!AllTime)
            {
                var count = Period switch { 2 => 3, 3 => 7, _ => 8 };
                var start = Since;
                var days = (Until - start).Days;
                DateTime Edge(int index) => Period == 1 ? start.AddHours(index * 3) : start.AddDays(index * days / count);
                return Enumerable.Range(0, count).Select(i =>
                {
                    var a = Edge(i);
                    var b = Edge(i + 1);
                    var label = Period == 1 ? $"{a:HH:mm}" : Period <= 3 ? $"{a:dd.MM}" : $"{a:dd.MM} – {b.AddDays(-1):dd.MM}";
                    return new ChartItem(label, Activity.Between(plays, a, b), "#24E0C3");
                }).ToArray();
            }
            return Enumerable.Range(-7, 8).Select(offset =>
            {
                var first = Week.AddDays(7 * offset);
                var time = Enumerable.Range(0, 7).Sum(i => Activity.Seconds(plays, first.AddDays(i)));
                return new ChartItem($"{first:dd.MM} – {first.AddDays(6):dd.MM}", time, "#24E0C3");
            }).ToArray();
        }
    }

    [ObservableProperty] private DateTime _month = new(DateTime.Today.Year, DateTime.Today.Month, 1);
    public string MonthTitle => Month.ToString("MMMM yyyy", Locale.Culture);
    public string[] Weekdays => [T("Пн", "Mon"), T("Вт", "Tue"), T("Ср", "Wed"), T("Чт", "Thu"), T("Пт", "Fri"), T("Сб", "Sat"), T("Вс", "Sun")];
    public IEnumerable<MoodDay> Calendar
    {
        get
        {
            var entries = VisibleHistory.ToArray();
            int offset = ((int)Month.DayOfWeek + 6) % 7;
            for (var i = 0; i < 42; ++i)
            {
                var day = Month.AddDays(i - offset);
                if (day.Month != Month.Month)
                {
                    yield return new MoodDay("", "", "Transparent", "", false);
                    continue;
                }
                var scores = entries.Where(p => p.Entry.StartTime.ToLocalTime().Date == day && p.Entry.Rating.HasValue)
                    .Select(p => (double)p.Entry.Rating!.Value).ToArray();
                var seconds = Activity.Seconds(entries, day);
                int rating = scores.Length == 0 ? 0 : (int)Math.Round(scores.Average(), MidpointRounding.AwayFromZero);
                string face = rating switch { 1 => "😞", 2 => "🙁", 3 => "😐", 4 => "🙂", 5 => "😄", _ => seconds > 0 ? "•" : "" };
                string color = rating switch { 1 => "#743C54", 2 => "#694342", 3 => "#61522F", 4 => "#24535B", 5 => "#088D7B", _ => seconds > 0 ? "#165158" : "#242939" };
                string mood = scores.Length == 0 ? T("Без оценки", "Unrated") : $"{scores.Average():0.#} / 5";
                yield return new MoodDay(day.Day.ToString(), face, color, $"{day:dd.MM} · {Time(seconds)} · {mood}", day == DateTime.Today);
            }
        }
    }

    [RelayCommand]
    private void ChangeMonth(string direction)
    {
        var next = Month.AddMonths(direction == "-" ? -1 : 1);
        if (next > DateTime.Today) return;
        Month = next;
        OnPropertyChanged(nameof(Calendar));
        OnPropertyChanged(nameof(MonthTitle));
    }

    public IEnumerable<Column> StartHours => Histogram(Enumerable.Range(0, 8).Select(i => $"{3*i:00}–{3*i+3:00}").ToArray(),
        PeriodHistory.Select(p => p.Entry.StartTime.ToLocalTime().Hour / 3));

    public IEnumerable<Column> ScoreCounts => Histogram(["1 ★","2 ★","3 ★","4 ★","5 ★"],
        PeriodHistory.Where(p => p.Entry.Rating.HasValue).Select(p => p.Entry.Rating!.Value - 1));

    private static IEnumerable<Column> Histogram(string[] labels, IEnumerable<int> indices)
    {
        var values = new int[labels.Length];
        foreach (var index in indices)
            if (index >= 0 && index < values.Length) values[index]++;
        var peak = values.Max();
        return labels.Select((label, i) => new Column(label, values[i], peak));
    }
}
