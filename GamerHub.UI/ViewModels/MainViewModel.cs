using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GamerHub.Application.DTOs;
using GamerHub.Application.Interfaces;
using System.Collections.ObjectModel;

namespace GamerHub.UI.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly IGameService _gameService;
    private readonly HomeViewModel _homeViewModel;
    private readonly LibraryViewModel _libraryViewModel;
    private readonly GalleryViewModel _galleryViewModel;
    private readonly StatisticsViewModel _statisticsViewModel;
    private readonly SettingsViewModel _settingsViewModel;

    [ObservableProperty]
    private bool _isGameRunning;

    [ObservableProperty]
    private string _activeGameTitle = string.Empty;

    [ObservableProperty]
    private string _activeGameTimerText = "00:00:00";

    [ObservableProperty]
    private bool _isProfilePopupOpen;

    [ObservableProperty]
    private object? _currentView;

    [ObservableProperty]
    private AppSection _selectedSection;

    public ObservableCollection<GameDto> Games { get; } = new();

    public MainViewModel(
        IGameService gameService,
        HomeViewModel homeViewModel,
        LibraryViewModel libraryViewModel,
        GalleryViewModel galleryViewModel,
        StatisticsViewModel statisticsViewModel,
        SettingsViewModel settingsViewModel)
    {
        _gameService = gameService ?? throw new ArgumentNullException(nameof(gameService));
        _homeViewModel = homeViewModel ?? throw new ArgumentNullException(nameof(homeViewModel));
        _libraryViewModel = libraryViewModel ?? throw new ArgumentNullException(nameof(libraryViewModel));
        _galleryViewModel = galleryViewModel ?? throw new ArgumentNullException(nameof(galleryViewModel));
        _statisticsViewModel = statisticsViewModel ?? throw new ArgumentNullException(nameof(statisticsViewModel));
        _settingsViewModel = settingsViewModel ?? throw new ArgumentNullException(nameof(settingsViewModel));

        Navigate(AppSection.Home);
    }

    [RelayCommand]
    private void ToggleProfilePopup()
    {
        IsProfilePopupOpen = !IsProfilePopupOpen;
    }

    [RelayCommand]
    private void Navigate(AppSection section)
    {
        SelectedSection = section;
        CurrentView = section switch
        {
            AppSection.Home => _homeViewModel,
            AppSection.Library => _libraryViewModel,
            AppSection.Gallery => _galleryViewModel,
            AppSection.Statistics => _statisticsViewModel,
            AppSection.Settings => _settingsViewModel,
            _ => CurrentView
        };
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
