using GamerHub.UI.ViewModels;

namespace GamerHub.UI.Services;

public enum OverlayCorner { TopLeft, TopRight, BottomLeft, BottomRight }

public sealed class OverlaySession
{
    public const int ExpandedMs = 7000;
    private Guid? _game;
    private bool _visible;
    private long _expandedUntil;

    // Keep the user's choice across Alt+Tab, but never carry it to the next game.
    public bool Update(Guid? foreground, Guid? running, bool enabled, bool automatic, long now)
    {
        Guid? game = enabled ? foreground ?? running : null;
        if (_game != game)
        {
            _game = game;
            _visible = automatic && game != null;
            _expandedUntil = 0;
        }
        if (!_visible || foreground == null) return false;
        if (_expandedUntil == 0) _expandedUntil = now + ExpandedMs;
        return true;
    }

    public void Toggle(long now)
    {
        if (_game == null) return;
        _visible = !_visible;
        _expandedUntil = now + ExpandedMs;
    }

    public bool Compact(bool collapse, long now) => collapse && now >= _expandedUntil;

    public static long Elapsed(DateTime? start, DateTime now) =>
        start.HasValue ? Math.Max(0, (now.Ticks - start.Value.Ticks) / TimeSpan.TicksPerSecond) : 0;

    public static (long Elapsed, long Today, long Total) Times(GameCard game, DateTime? start, DateTime now)
    {
        var midnight = now.ToLocalTime().Date.ToUniversalTime();
        long elapsed = Elapsed(start, now);
        long today = 0, saved = 0;
        foreach (var session in game.Data.Sessions)
        {
            // SQLite already includes the current session up to the last 30-second checkpoint.
            if (session.StartTime == start)
            {
                saved = session.DurationSeconds;
                continue;
            }
            today += Math.Max(0, (Math.Min(now.Ticks, session.EndTime.Ticks) -
                Math.Max(midnight.Ticks, session.StartTime.Ticks)) / TimeSpan.TicksPerSecond);
        }
        today += Math.Min(elapsed, (now.Ticks - midnight.Ticks) / TimeSpan.TicksPerSecond);
        return (elapsed, today, game.Data.TotalPlayTimeSeconds + Math.Max(0, elapsed - saved));
    }
}
