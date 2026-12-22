using GamerHub.Domain.Entities;
using GamerHub.UI.Services;
using GamerHub.UI.ViewModels;

namespace GamerHub.Tests;

public class YearReviewTests
{
    private static Play PlayAt(GameCard card, DateTime local, int minutes) => new(card, new Session
    {
        GameId = card.Id, StartTime = local.ToUniversalTime(), EndTime = local.AddMinutes(minutes).ToUniversalTime()
    });

    [Theory]
    [InlineData(2026, 12, 23, null)]
    [InlineData(2026, 12, 24, 2026)]
    [InlineData(2026, 12, 31, 2026)]
    [InlineData(2027, 1, 1, 2026)]
    [InlineData(2027, 1, 2, null)]
    [InlineData(2028, 2, 29, null)]
    [InlineData(2030, 12, 24, 2030)]
    public void UnlockUsesLocalCalendar(int year, int month, int day, int? expected)
    {
        var date = new DateTime(year, month, day);
        Assert.Equal(expected, YearReview.AvailableYear(date));
        Assert.Equal(expected, YearReview.AvailableYear(date.AddDays(1).AddTicks(-1)));
    }

    [Fact]
    public void MidnightSplitsTimeWithoutCountingHiddenOrEmptySessions()
    {
        var game = new GameCard(new Game { Title = "A" });
        var hidden = new GameCard(new Game { Hidden = true });
        var local = new DateTime(2026, 12, 31, 23, 45, 0);
        Play[] entries = [PlayAt(game, local, 50), PlayAt(hidden, local, 90), PlayAt(game, local, 0)];
        var before = new YearReview(2026, entries, [], []);
        var after = new YearReview(2027, entries, [], []);
        Assert.Equal(900, before.Total);
        Assert.Equal(2100, after.Total);
        Assert.Equal(900, before.Months[11]);
        Assert.Equal(2100, after.Months[0]);
        Assert.Single(before.Sessions);
        Assert.Equal(1, before.TimeOfDay[3]);
        Assert.Equal(0, after.TimeOfDay.Sum());
        Assert.Equal(game, after.Games.Single().Game);
        Assert.Equal(1, after.Days);
        Assert.Empty(new YearReview(2028, entries, [], []).Games);
    }

    [Fact]
    public void StreaksAndRankingsIncludeLeapDayAndUseOnlyThatYearsRecords()
    {
        var start = new DateTime(2028, 2, 28, 17, 0, 0);
        var first = new GameCard(new Game { Title = "A", CreatedAt = start.ToUniversalTime() });
        var second = new GameCard(new Game { Title = "B", CreatedAt = start.AddYears(-1).ToUniversalTime() });
        var target = AlbumTarget.From(first);
        var result = new YearReview(2028,
            [PlayAt(first, start, 10), PlayAt(first, start.AddDays(1), 30), PlayAt(second, start.AddDays(2), 20),
             PlayAt(first, start.AddDays(2), 25), PlayAt(second, start.AddDays(6), 15)],
            [first, second],
            [new Photo(target, new Screenshot { CreatedAt = start.ToUniversalTime() }),
             new Photo(target, new Screenshot { CreatedAt = start.AddYears(1).ToUniversalTime() })]);
        Assert.Equal(3, result.Streak);
        Assert.Equal(4, result.Days);
        Assert.Equal(45 * 60, result.BestDaySeconds);
        Assert.Equal(new DateTime(2028, 3, 1), result.BestDay);
        Assert.Equal(6000, result.Total);
        Assert.Equal(3900, result.Games.First().Seconds);
        Assert.Equal(1800, result.Sessions.First().Seconds);
        Assert.Equal(5, result.TimeOfDay[2]);
        Assert.Equal(1, result.Screenshots);
        Assert.Equal(1, result.Added);
        Assert.False(result.Sample);
        Assert.True(YearReview.Preview(2028).Sample);
    }
}
