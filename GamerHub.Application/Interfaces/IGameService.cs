using GamerHub.Application.DTOs;

namespace GamerHub.Application.Interfaces;

public interface IGameService
{
    Task<IEnumerable<GameDto>> GetAllGamesAsync();
}