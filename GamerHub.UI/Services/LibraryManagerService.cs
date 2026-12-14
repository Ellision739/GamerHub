using GamerHub.Application.DTOs;
using GamerHub.Application.Interfaces;
using GamerHub.Domain.Entities;
using Microsoft.Extensions.Logging;
using System.IO;

namespace GamerHub.UI.Services;

public sealed class LibraryManagerService(
    SteamScannerService steam, LocalFolderScannerService local, SteamGridDbService covers,
    IGameRepository repository, JournalStore store, Preferences settings, ILogger<LibraryManagerService> logger)
{
    public async Task ScanAndSyncLibraryAsync(CancellationToken token, Action? onImported = null)
    {
        var known = (await repository.GetAllAsync()).OrderBy(g => g.Hidden)
            .DistinctBy(g => GameDiscovery.Key(g.ExecutablePath), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => GameDiscovery.Key(g.ExecutablePath), StringComparer.OrdinalIgnoreCase);
        var found = new List<DiscoveredGameDto>();
        if (settings.Steam)
            Scan(steam.ScanSteamGames);
        if (settings.Folder is { Length: > 0 } folder)
            Scan(() => local.ScanDirectory(folder));

        foreach (var dto in found)
        {
            token.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(dto.ExecutablePath)) continue;
            if (GameDiscovery.IsUtility(dto.Title, dto.ExecutablePath)) continue;
            dto.ExecutablePath = GameDiscovery.Key(dto.ExecutablePath);
            if (!known.ContainsKey(dto.ExecutablePath))
            {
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
            }

        }

        // Tracking can begin even when the artwork provider is offline or slow.
        onImported?.Invoke();
        foreach (var game in known.Values)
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
