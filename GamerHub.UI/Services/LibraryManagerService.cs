using GamerHub.Application.DTOs;
using GamerHub.Application.Interfaces;
using GamerHub.Domain.Entities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.IO;

namespace GamerHub.UI.Services;

public sealed class LibraryManagerService(
    SteamScannerService steam, LocalFolderScannerService local, SteamGridDbService covers,
    IGameRepository repository, IConfiguration settings, ILogger<LibraryManagerService> logger)
{
    public async Task ScanAndSyncLibraryAsync(CancellationToken token, Action? onImported = null)
    {
        var known = (await repository.GetAllAsync()).ToDictionary(g => g.ExecutablePath, StringComparer.OrdinalIgnoreCase);
        var missingCovers = new Dictionary<Guid, string>();
        var found = new List<DiscoveredGameDto>();
        if (!string.Equals(settings["Library:ScanSteam"], "false", StringComparison.OrdinalIgnoreCase))
            Scan(steam.ScanSteamGames);
        if (settings["Library:GamesFolder"] is { Length: > 0 } folder)
            Scan(() => local.ScanDirectory(folder));

        foreach (var dto in found)
        {
            token.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(dto.ExecutablePath)) continue;
            if (!known.TryGetValue(dto.ExecutablePath, out var game))
            {
                game = new Game
                {
                    Title = dto.Title,
                    ExecutableName = dto.ExecutableName,
                    ExecutablePath = dto.ExecutablePath,
                    CoverUrl = dto.CoverUrl ?? string.Empty
                };
                await repository.AddAsync(game);
                known.Add(dto.ExecutablePath, game);
            }
            if (dto.Source == "Local" && string.IsNullOrWhiteSpace(game.CoverUrl))
                missingCovers[game.Id] = game.Title;
        }

        // Tracking can begin even when the artwork provider is offline or slow.
        onImported?.Invoke();
        foreach (var (id, title) in missingCovers)
        {
            token.ThrowIfCancellationRequested();
            if (await covers.FetchCoverUrlAsync(title, token) is { Length: > 0 } url)
                await repository.SetCoverAsync(id, url);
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
