using GamerHub.Application.DTOs;
using GamerHub.Application.Interfaces;
using System.Collections.ObjectModel;

namespace GamerHub.UI.ViewModels;

public class MainViewModel
{
    private readonly IGameService _gameService;
    public ObservableCollection<GameDto> Games { get; set; } = new ObservableCollection<GameDto>();
    public MainViewModel(IGameService gameService)
    {
        _gameService = gameService;
    }

    public async Task LoadGamesAsync()
    {
        var games = await _gameService.GetAllGamesAsync();
        Games.Clear();
        foreach (var game in games)
        {
            Games.Add(game);
        }
    }
}