using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Globalization;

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
    public string MeanScore => Games.Select(g => (double?)g.Data.Score).Average() is { } mean ? $"{mean:0.0} / 10" : "—";
    public string FavoriteGenre => Genres().FirstOrDefault(g => g.Label != "Без жанра")?.Label ?? "—";
    private IEnumerable<ChartItem> Genres() => Games.Where(g => g.Data.TotalPlayTimeSeconds > 0)
        .GroupBy(g => string.IsNullOrWhiteSpace(g.Data.Genre) ? "Без жанра" : g.Data.Genre.Trim(), StringComparer.OrdinalIgnoreCase)
        .Select(group => new ChartItem(group.Key, group.Sum(g => g.Data.TotalPlayTimeSeconds), ""))
        .OrderByDescending(item => item.Seconds);
    public ChartItem[] GenreShares
    {
        get
        {
            var groups = Genres().ToList();
            if (groups.Count > ChartColors.Length)
                groups = [.. groups.Take(5), new("Другие", groups.Skip(5).Sum(g => g.Seconds), "")];
            return groups.Select((item, i) => item with { Color = item.Label == "Без жанра" ? "#8996AC" : ChartColors[i] }).ToArray();
        }
    }

    public ChartItem[] Leaders => Top.Take(5).Select((b, i) =>
        new ChartItem(b.Label, b.Seconds, ChartColors[i], Math.Max(2, 1.24 * b.Percent))).ToArray();
    public bool HasWeeklyTime => VisibleHistory.Any(p => p.Entry.EndTime > Week.AddDays(-49).ToUniversalTime()
        && p.Entry.StartTime < Week.AddDays(7).ToUniversalTime() && p.Entry.EndTime > p.Entry.StartTime);

    public ChartItem[] WeeklyTrend
    {
        get
        {
            var plays = VisibleHistory.ToArray();
            return Enumerable.Range(-7, 8).Select(offset =>
            {
                var first = Week.AddDays(7 * offset);
                var time = Enumerable.Range(0, 7).Sum(i => Activity.Seconds(plays, first.AddDays(i)));
                return new ChartItem($"{first:dd.MM} – {first.AddDays(6):dd.MM}", time, "#24E0C3");
            }).ToArray();
        }
    }

    [ObservableProperty] private DateTime _month = new(DateTime.Today.Year, DateTime.Today.Month, 1);
    public string MonthTitle => Month.ToString("MMMM yyyy", CultureInfo.GetCultureInfo("ru-RU"));
    public string[] Weekdays => ["Пн", "Вт", "Ср", "Чт", "Пт", "Сб", "Вс"];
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
                string mood = scores.Length == 0 ? "Без оценки" : $"{scores.Average():0.#} / 5";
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
        VisibleHistory.Select(p => p.Entry.StartTime.ToLocalTime().Hour / 3));

    public IEnumerable<Column> ScoreCounts => Histogram(["1 ★","2 ★","3 ★","4 ★","5 ★"],
        VisibleHistory.Where(p => p.Entry.Rating.HasValue).Select(p => p.Entry.Rating!.Value - 1));

    private static IEnumerable<Column> Histogram(string[] labels, IEnumerable<int> indices)
    {
        var values = new int[labels.Length];
        foreach (var index in indices)
            if (index >= 0 && index < values.Length) values[index]++;
        var peak = values.Max();
        return labels.Select((label, i) => new Column(label, values[i], peak));
    }
}
