using GamerHub.Domain.Entities;

namespace GamerHub.Application.Interfaces;

public interface IGameRepository
{
    Task<IEnumerable<Game>> GetAllAsync();
    Task AddAsync(Game game);
    Task SetCoverAsync(Guid gameId, string url);
    Task<Game> SaveSessionAsync(Guid sessionId, Guid gameId, DateTime startUtc, DateTime endUtc);
}
