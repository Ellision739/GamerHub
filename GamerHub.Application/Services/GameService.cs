using GamerHub.Application.DTOs;
using GamerHub.Application.Interfaces;

namespace GamerHub.Application.Services;

public class GameService : IGameService
{
    private readonly IGameRepository _gameRepository;
    public GameService(IGameRepository gameRepository)
    {
        _gameRepository = gameRepository;
    }

    public async Task<IEnumerable<GameDto>> GetAllGamesAsync()
    {
        var games = await _gameRepository.GetAllAsync();
        return games.Select(g => new GameDto
        {
            Id = g.Id,
            Title = g.Title,
            ExecutablePath = g.ExecutablePath,
            CoverUrl = g.CoverImagePath,
            TotalPlayTime = TimeSpan.FromMinutes(g.TotalPlayTimeMinutes),
            Status = g.Status
        });
    }
}