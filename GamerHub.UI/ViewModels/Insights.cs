using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Globalization;

namespace GamerHub.UI.ViewModels;

public record MoodDay(string Number, string Face, string Color, string Hint, bool Today);
public record Column(string Label, int Value, int Peak)
{
    public double Height => Peak == 0 ? 2 : Math.Max(2, 78d * Value / Peak);
}

public partial class MainViewModel
{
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
                string color = rating switch { 1 => "#743C54", 2 => "#694342", 3 => "#61522F", 4 => "#24535B", 5 => "#235D48", _ => seconds > 0 ? "#48356A" : "#262134" };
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
