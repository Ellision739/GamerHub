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
}