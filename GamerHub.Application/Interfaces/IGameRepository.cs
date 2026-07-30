using GamerHub.Domain.Entities;

namespace GamerHub.Application.Interfaces;

public interface IGameRepository
{
    Task<IEnumerable<Game>> GetAllAsync();
    Task AddAsync(Game game);
}