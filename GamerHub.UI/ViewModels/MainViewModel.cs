using CommunityToolkit.Mvvm.Input;
using GamerHub.Application.DTOs;
using GamerHub.Application.Interfaces;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace GamerHub.UI.ViewModels;

public partial class MainViewModel : INotifyPropertyChanged
{
    private readonly IGameService _gameService;

    private bool _isGameRunning;
    private string _activeGameTitle = string.Empty;
    private string _activeGameTimerText = "00:00:00";
    private bool _isProfilePopupOpen;

    public event PropertyChangedEventHandler? PropertyChanged;

    public bool IsGameRunning
    {
        get => _isGameRunning;
        set => SetField(ref _isGameRunning, value);
    }

    public string ActiveGameTitle
    {
        get => _activeGameTitle;
        set => SetField(ref _activeGameTitle, value);
    }

    public string ActiveGameTimerText
    {
        get => _activeGameTimerText;
        set => SetField(ref _activeGameTimerText, value);
    }

    public bool IsProfilePopupOpen
    {
        get => _isProfilePopupOpen;
        set => SetField(ref _isProfilePopupOpen, value);
    }

    public ObservableCollection<GameDto> Games { get; } = new ObservableCollection<GameDto>();
    public MainViewModel(IGameService gameService)
    {
        _gameService = gameService ?? throw new ArgumentNullException(nameof(gameService));
    }

    [RelayCommand]
    private void ToggleProfilePopup()
    {
        IsProfilePopupOpen = !IsProfilePopupOpen;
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
    protected bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }
    protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}