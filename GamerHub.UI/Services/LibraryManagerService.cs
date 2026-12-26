using GamerHub.Application.DTOs;
using GamerHub.Application.Interfaces;
using GamerHub.Domain.Entities;
using Microsoft.Extensions.Logging;
using System.IO;

namespace GamerHub.UI.Services;

public sealed class LibraryManagerService(
    SteamScannerService steam, LocalFolderScannerService local, SteamGridDbService covers, SteamGenres genres,
    IGameRepository repository, JournalStore store, Preferences settings, ILogger<LibraryManagerService> logger)
{
    public async Task ScanAndSyncLibraryAsync(CancellationToken token, Action? onImported = null)
    {
        var library = (await repository.GetAllAsync()).ToList();
        var known = library.Where(g => g.ExecutablePath.Length > 0).OrderBy(g => g.Hidden)
            .DistinctBy(g => GameDiscovery.Key(g.ExecutablePath), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => GameDiscovery.Key(g.ExecutablePath), StringComparer.OrdinalIgnoreCase);
        var found = new List<DiscoveredGameDto>();
        if (settings.Steam)
            Scan(steam.ScanSteamGames);
        if (settings.Folder is { Length: > 0 } folder)
            Scan(() => local.ScanDirectory(folder));

        var excluded = store.ExcludedPaths();
        bool changed = false;
        foreach (var dto in found)
        {
            token.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(dto.ExecutablePath)) continue;
            if (GameDiscovery.IsUtility(dto.Title, dto.ExecutablePath)) continue;
            dto.ExecutablePath = GameDiscovery.Key(dto.ExecutablePath);
            if (excluded.Contains(dto.ExecutablePath)) continue;
            if (!known.ContainsKey(dto.ExecutablePath))
            {
                var matches = library.Where(g => !g.Hidden && g.ExecutablePath.Length == 0
                    && g.Title.Equals(dto.Title, StringComparison.OrdinalIgnoreCase)).ToArray();
                // A hidden past game must not reappear as a new entry after installation.
                if (matches.Length == 0 && library.Any(g => g.Hidden &&
                    g.Title.Equals(dto.Title, StringComparison.OrdinalIgnoreCase))) continue;
                if (matches.Length == 1 &&
                    found.Where(f => f.Title.Equals(dto.Title, StringComparison.OrdinalIgnoreCase))
                        .Select(f => f.ExecutablePath).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 1 &&
                    store.LinkInstallation(matches[0].Id, "", dto.ExecutablePath, dto.LaunchPath))
                {
                    changed = true;
                    matches[0].ExecutablePath = dto.ExecutablePath;
                    known.Add(dto.ExecutablePath, matches[0]);
                    continue;
                }
                var game = new Game
                {
                    Title = dto.Title,
                    ExecutableName = dto.ExecutableName,
                    ExecutablePath = dto.ExecutablePath,
                    LaunchPath = dto.LaunchPath,
                    CoverUrl = dto.CoverUrl ?? string.Empty
                };
                await repository.AddAsync(game);
                known.Add(dto.ExecutablePath, game);
                library.Add(game);
                changed = true;
            }
        }

        // Tracking can begin even when the artwork provider is offline or slow.
        if (changed) onImported?.Invoke();
        await Task.WhenAll(FillGenresAsync(), FillCoversAsync());

        async Task FillGenresAsync()
        {
            var pending = library.Where(g => !g.Hidden && !g.GenresResolved
                && (SteamGenres.ExplicitTitle(g.Title) || SteamGenres.Split(g.Genre).Length < 2)
                && !GameDiscovery.IsUtility(g.Title, g.ExecutablePath));
            await Parallel.ForEachAsync(pending, new ParallelOptions { CancellationToken = token, MaxDegreeOfParallelism = 2 },
                async (game, ct) =>
                {
                    var genre = await genres.FindAsync(game.Title, ct);
                    if (genre != null && store.ResolveGenres(game.Id, game.Title, game.Genre, genre))
                        onImported?.Invoke();
                });
        }

        async Task FillCoversAsync()
        {
            foreach (var game in library)
            {
                token.ThrowIfCancellationRequested();
                if (!settings.Covers || !covers.Enabled) break;
                if (game.Hidden || File.Exists(game.CoverImagePath) ||
                    File.Exists(SteamGridDbService.CachePath(store.Root, game.CoverUrl))) continue;
                if (SteamGridDbService.IsArtworkUrl(game.CoverUrl))
                {
                    if (await covers.RestoreAsync(game.CoverUrl, token)) onImported?.Invoke();
                    continue;
                }
                if (await covers.FetchCoverUrlAsync(game.Title, token) is { Length: > 0 } url)
                {
                    store.SetRemoteCover(game.Id, game.CoverUrl, url);
                    onImported?.Invoke();
                }
            }
        }

        void Scan(Func<IEnumerable<DiscoveredGameDto>> source)
        {
            try
            {
                foreach (var game in source())
                {
                    token.ThrowIfCancellationRequested();
                    found.Add(game);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                logger.LogWarning(ex, "Library scan interrupted");
            }
        }
    }
}
