using GamerHub.UI.ViewModels;

namespace GamerHub.UI.Services;

public sealed record AnnualGame(GameCard Game, long Seconds);
public sealed record AnnualSession(GameCard Game, DateTime Start, long Seconds);

public sealed class YearReview
{
    public static int? AvailableYear(DateTime localDate) => (localDate.Month, localDate.Day) switch
    {
        (12, >= 24) => localDate.Year,
        (1, 1) => localDate.Year - 1,
        _ => null
    };

    public int Year { get; }
    public AnnualGame[] Games { get; }
    public AnnualSession[] Sessions { get; }
    public long[] Months { get; } = new long[12];
    public int[] TimeOfDay { get; } = new int[4];
    public long Total => Months.Sum();
    public int Days { get; }
    public int Streak { get; }
    public DateTime? BestDay { get; }
    public long BestDaySeconds { get; }
    public int Screenshots { get; }
    public int Added { get; }
    public bool Sample { get; private init; }

    public YearReview(int year, IEnumerable<Play> entries, IEnumerable<GameCard> library, IEnumerable<Photo> photos)
    {
        Year = year;
        var first = new DateTime(year, 1, 1, 0, 0, 0, DateTimeKind.Local);
        var from = first.ToUniversalTime();
        var until = first.AddYears(1).ToUniversalTime();
        bool InYear(DateTime utc) => utc >= from && utc < until;
        Added = library.Count(g => !g.Data.Hidden && InYear(g.Data.CreatedAt));
        Screenshots = photos.Count(p => !p.IsVideo && InYear(p.Image.CreatedAt) && !p.Game.Hidden);
        var days = new SortedDictionary<DateTime, long>();
        var sessions = new List<AnnualSession>();

        foreach (var play in entries)
        {
            if (play.Game.Data.Hidden) continue;
            var start = play.Entry.StartTime < from ? from : play.Entry.StartTime;
            var end = play.Entry.EndTime > until ? until : play.Entry.EndTime;
            long SecondsTo(DateTime instant) => (instant - start).Ticks / TimeSpan.TicksPerSecond;
            if (SecondsTo(end) <= 0) continue;
            var local = start.ToLocalTime();
            sessions.Add(new AnnualSession(play.Game, local, SecondsTo(end)));
            if (InYear(play.Entry.StartTime)) TimeOfDay[local.Hour / 6]++;
            // Use local midnights, even on days whose length differs from 24 hours.
            for (var date = local.Date; date.ToUniversalTime() < end; date = date.AddDays(1))
            {
                var tomorrow = date.AddDays(1).ToUniversalTime();
                long seconds = SecondsTo(tomorrow < end ? tomorrow : end) - Math.Max(0, SecondsTo(date.ToUniversalTime()));
                if (seconds <= 0) continue;
                Months[date.Month - 1] += seconds;
                days[date] = days.GetValueOrDefault(date) + seconds;
            }
        }
        Sessions = sessions.OrderByDescending(s => s.Seconds).ToArray();
        Games = sessions.GroupBy(s => s.Game.Id)
            .Select(g => new AnnualGame(g.First().Game, g.Sum(s => s.Seconds)))
            .OrderByDescending(g => g.Seconds).ThenBy(g => g.Game.Title).ToArray();
        Days = days.Count;
        if (Days == 0) return;
        var best = days.MaxBy(d => d.Value);
        BestDay = best.Key;
        BestDaySeconds = best.Value;
        int run = 0;
        DateTime? previous = null;
        foreach (var date in days.Keys)
        {
            run = previous?.AddDays(1) == date ? run + 1 : 1;
            Streak = Math.Max(Streak, run);
            previous = date;
        }
    }

    // Generated only in the demo. These records never enter the journal.
    public static YearReview Preview(int year)
    {
        var titles = new[] { "Midnight Rally", "Echo Isles", "Northwind", "City of Stars", "Delta Drift" };
        var games = titles.Select(title => new GameCard(new Domain.Entities.Game
        {
            Title = title, CreatedAt = new DateTime(year, 1, 8, 12, 0, 0, DateTimeKind.Utc)
        })).ToArray();
        var random = new Random(41);
        var plays = new List<Play>();
        for (var day = new DateTime(year, 1, 8); day < new DateTime(year, 12, 24); day = day.AddDays(1))
        {
            if (random.Next(10) < 4) continue;
            var start = day.AddHours(random.Next(12, 23)).ToUniversalTime();
            var game = games[random.Next(8) % games.Length];
            plays.Add(new Play(game, new Domain.Entities.Session
            {
                GameId = game.Id, StartTime = start, EndTime = start.AddMinutes(random.Next(20, 200))
            }));
        }
        return new YearReview(year, plays, games, []) { Sample = true };
    }
}
