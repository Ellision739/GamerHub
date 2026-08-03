using CommunityToolkit.Mvvm.ComponentModel;
using GamerHub.Application.Interfaces;
using GamerHub.UI.Services;

namespace GamerHub.UI.ViewModels;

public partial class HomeViewModel : ObservableObject
{
    private readonly IGameTrackerService _gameTracker;
    private readonly IGameRepository _gameRepository;

    [ObservableProperty]
    private string _gameTitle = string.Empty;

    [ObservableProperty]
    private string _gameStatusText = string.Empty;

    [ObservableProperty]
    private string _coverUrl = string.Empty;

    public HomeViewModel(IGameTrackerService gameTracker, IGameRepository gameRepository)
    {
        _gameTracker = gameTracker;
        _gameRepository = gameRepository;

        _gameTracker.GameStatusChanged += OnGameStatusChanged;

        _ = InitializeAsync();
    }

    private async Task InitializeAsync()
    {
        var games = await _gameRepository.GetAllAsync();

        _gameTracker.TrackedExeNames = games
            .Where(g => !string.IsNullOrEmpty(g.ExecutableName))
            .Select(g => g.ExecutableName)
            .ToList();

        var lastGame = await _gameRepository.GetLastPlayedGameAsync();
        if (lastGame != null)
        {
            GameTitle = lastGame.Title;
            CoverUrl = lastGame.CoverUrl;
            GameStatusText = "Прошлая игра";
        }
    }

    private async void OnGameStatusChanged(string exeName, bool isRunning)
    {
        if (isRunning)
        {
            var game = await _gameRepository.GetByExecutableNameAsync(exeName);
            if (game != null)
            {
                GameTitle = game.Title;
                CoverUrl = game.CoverUrl;
                GameStatusText = "Сейчас в игре";

                await _gameRepository.UpdateLastPlayedTimeAsync(game.Id);
            }
        }
        else
        {
            GameStatusText = "Прошлая игра";
        }
    }
}
