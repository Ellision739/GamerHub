using GamerHub.Application.Interfaces;
using GamerHub.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace GamerHub.Infrastructure.Persistence.Repositories;

public class GameRepository : IGameRepository
{
    private readonly IDbContextFactory<AppDbContext> _contextFactory;
    public GameRepository(IDbContextFactory<AppDbContext> contextFactory)
    {
        _contextFactory = contextFactory;
    }

    public async Task<IEnumerable<Game>> GetAllAsync()
    {
        await using var context = await _contextFactory.CreateDbContextAsync();
        return await context.Games.AsNoTracking().ToListAsync();
    }

    public async Task AddAsync(Game game)
    {
        await using var context = await _contextFactory.CreateDbContextAsync();
        await context.Games.AddAsync(game);
        await context.SaveChangesAsync();
    }

    public async Task<Game?> GetLastPlayedGameAsync()
    {
        await using var context = await _contextFactory.CreateDbContextAsync();
        return await context.Games
            .AsNoTracking()
            .Where(g => g.LastPlayedAt != null)
            .OrderByDescending(g => g.LastPlayedAt)
            .FirstOrDefaultAsync();
    }

    public async Task<Game?> GetByExecutableNameAsync(string exeName)
    {
        await using var context = await _contextFactory.CreateDbContextAsync();
        return await context.Games
            .AsNoTracking()
            .FirstOrDefaultAsync(g => g.ExecutableName.ToLower() == exeName.ToLower());
    }

    public async Task UpdateLastPlayedTimeAsync(Guid gameId)
    {
        await using var context = await _contextFactory.CreateDbContextAsync();
        var game = await context.Games.FindAsync(gameId);

        if (game != null)
        {
            game.LastPlayedAt = DateTime.UtcNow;
            game.TotalSessionsCount++;
            await context.SaveChangesAsync();
        }
    }
}