using GamerHub.Application.Interfaces;
using GamerHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace GamerHub.Infrastructure.Persistence.Repositories;

public sealed class GameRepository(IDbContextFactory<AppDbContext> factory) : IGameRepository
{
    public async Task<IEnumerable<Game>> GetAllAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Games.AsNoTracking().OrderByDescending(g => g.LastPlayedAt)
            .ThenBy(g => g.Title).ToListAsync();
    }

    public async Task AddAsync(Game game)
    {
        await using var db = await factory.CreateDbContextAsync();
        db.Games.Add(game);
        await db.SaveChangesAsync();
    }

    public async Task SetCoverAsync(Guid gameId, string url)
    {
        await using var db = await factory.CreateDbContextAsync();
        await db.Games.Where(game => game.Id == gameId && game.CoverUrl == string.Empty)
            .ExecuteUpdateAsync(setters => setters.SetProperty(game => game.CoverUrl, url));
    }

    public async Task<Game> SaveSessionAsync(Guid sessionId, Guid gameId, DateTime startUtc, DateTime endUtc)
    {
        await using var db = await factory.CreateDbContextAsync();
        var game = await db.Games.SingleAsync(g => g.Id == gameId);
        var session = await db.Sessions.FindAsync(sessionId);
        if (session is null)
        {
            session = new Session { Id = sessionId, GameId = gameId, StartTime = startUtc, EndTime = startUtc };
            db.Sessions.Add(session);
            if (game.Status == GamerHub.Domain.Enums.GameStatus.NotStarted)
                game.Status = GamerHub.Domain.Enums.GameStatus.InProgress;
            game.LastPlayedAt = startUtc;
            game.TotalSessionsCount++;
        }
        else if (session.GameId != gameId || session.StartTime != startUtc)
        {
            throw new InvalidOperationException("Session does not match the game or start time.");
        }

        // Repeated checkpoints must only count time since the previous save.
        if (endUtc > session.EndTime)
        {
            var seconds = (int)(endUtc - startUtc).TotalSeconds;
            game.TotalPlayTimeSeconds += seconds - session.DurationSeconds;
            session.DurationSeconds = seconds;
            session.EndTime = endUtc;
        }
        await db.SaveChangesAsync();
        return game;
    }
}
