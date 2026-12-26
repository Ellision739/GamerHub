using GamerHub.Application.Interfaces;
using System.IO;
using GamerHub.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace GamerHub.UI.Services;

public sealed class GameTrackerService(
    IGameRepository repository, IProcessTracker processes, LibraryManagerService library,
    ILogger<GameTrackerService> logger) : IGameTrackerService
{
    private sealed record PlaySession(Guid Id, Game Game, DateTime Start);
    private PlaySession? _active;
    private DateTime _lastSave;
    private const int RefreshAndNotify = 1, RefreshOnly = 2;
    private int _libraryChanged;
    private int _rescan;
    public event Action<Guid, Game, DateTime>? SessionSaved;
    public event Action<Guid>? SessionFinished;
    public event Action<string>? ScanStatus;
    public void Refresh(bool scan = false, bool notify = true)
    {
        if (notify) Interlocked.Exchange(ref _libraryChanged, RefreshAndNotify);
        else Interlocked.CompareExchange(ref _libraryChanged, RefreshOnly, 0);
        if (scan) Interlocked.Exchange(ref _rescan, 1);
    }
    public event Action<Game?, DateTime?>? GameChanged;

    public async Task RunAsync(CancellationToken token)
    {
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(token);
        async Task<Game[]> TrackableGames() => (await repository.GetAllAsync())
            .Where(g => !g.Hidden && g.ExecutablePath.Length > 0 && !g.MarkedRemoved
                && !GameDiscovery.IsUtility(g.Title, g.ExecutablePath)).ToArray();
        var games = await TrackableGames();
        var nextFileCheck = DateTime.MinValue;
        HashSet<Guid>? missing = null;
        var nextScan = DateTime.MinValue;
        Task<bool>? scan = null;
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(3));
        try
        {
            do
            {
                if (scan is { IsCompleted: true })
                {
                    ScanStatus?.Invoke(await scan ? "" : T("Ошибка сканирования", "Scan failed"));
                    scan = null;
                }
                var refresh = Interlocked.Exchange(ref _libraryChanged, 0);
                if (refresh != 0)
                {
                    games = await TrackableGames();
                    if (refresh == RefreshAndNotify) GameChanged?.Invoke(_active?.Game ?? games.FirstOrDefault(), _active?.Start);
                }
                if (scan is null && (Interlocked.Exchange(ref _rescan, 0) != 0 || DateTime.UtcNow >= nextScan))
                {
                    ScanStatus?.Invoke(T("Идёт поиск игр…", "Looking for games…"));
                    scan = Task.Run(() => ScanAsync(lifetime.Token));
                    nextScan = DateTime.UtcNow.AddHours(1);
                }

                if (DateTime.UtcNow >= nextFileCheck)
                {
                    var current = await Task.Run(() => games.Where(g => !File.Exists(g.ExecutablePath) ||
                        (!string.IsNullOrWhiteSpace(g.LaunchPath) && !File.Exists(g.LaunchPath))).Select(g => g.Id).ToHashSet(), token);
                    if (missing != null && !missing.SetEquals(current))
                        GameChanged?.Invoke(_active?.Game ?? games.FirstOrDefault(), _active?.Start);
                    missing = current;
                    nextFileCheck = DateTime.UtcNow.AddSeconds(15);
                }

                var paths = games.Select(g => GameDiscovery.Key(g.ExecutablePath)).ToArray();
                var path = App.Demo ? null : await Task.Run(() => processes.FindRunningGame(paths), token);
                // A manual removal may have happened while checking the running processes.
                if (Volatile.Read(ref _libraryChanged) != 0) continue;
                var running = games.FirstOrDefault(g => string.Equals(GameDiscovery.Key(g.ExecutablePath), path, StringComparison.OrdinalIgnoreCase));
                await UpdateAsync(running, DateTime.UtcNow);
            }
            while (await timer.WaitForNextTickAsync(token));
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        finally
        {
            lifetime.Cancel();
            await UpdateAsync(null, DateTime.UtcNow);
            if (scan is not null) await scan;
        }
    }

    private async Task<bool> ScanAsync(CancellationToken token)
    {
        try
        {
            await library.ScanAndSyncLibraryAsync(token, () => Interlocked.Exchange(ref _libraryChanged, RefreshAndNotify));
            return true;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unable to update the game library");
        }
        return false;
    }

    private async Task UpdateAsync(Game? current, DateTime now)
    {
        if (_active is { } active)
        {
            var finished = current?.Id != active.Game.Id;
            if (!finished && now - _lastSave < TimeSpan.FromSeconds(30)) return;
            var saved = await repository.SaveSessionAsync(active.Id, active.Game.Id, active.Start, now);
            _lastSave = now;
            if (!finished)
            {
                SessionSaved?.Invoke(active.Id, saved, now);
                return;
            }
            _active = null;
            GameChanged?.Invoke(saved, null);
            SessionFinished?.Invoke(active.Id);
        }

        if (_active is null && current is not null)
        {
            var id = Guid.NewGuid();
            var game = await repository.SaveSessionAsync(id, current.Id, now, now);
            _active = new PlaySession(id, game, now);
            _lastSave = now;
            GameChanged?.Invoke(game, now);
        }
    }
}
