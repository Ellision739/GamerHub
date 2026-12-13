using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GamerHub.UI.Services;
using System.Windows.Threading;

namespace GamerHub.UI.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly Dictionary<AppSection, object> _pages;
    [ObservableProperty] private bool _isGameRunning;
    [ObservableProperty] private string _activeGameTitle = string.Empty;
    [ObservableProperty] private string _activeGameTimerText = "00:00:00";
    [ObservableProperty] private bool _isProfilePopupOpen;
    [ObservableProperty] private object? _currentView;
    [ObservableProperty] private AppSection _selectedSection;

    public MainViewModel(IGameTrackerService tracker, HomeViewModel home, LibraryViewModel library,
        GalleryViewModel gallery, StatisticsViewModel statistics, SettingsViewModel settings)
    {
        _pages = new()
        {
            [AppSection.Home] = home,
            [AppSection.Library] = library,
            [AppSection.Gallery] = gallery,
            [AppSection.Statistics] = statistics,
            [AppSection.Settings] = settings
        };

        DateTime? started = null;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (_, _) => UpdateTimer();
        tracker.GameChanged += (game, start) =>
        {
            IsGameRunning = start.HasValue;
            ActiveGameTitle = start.HasValue ? game!.Title : string.Empty;
            started = start;
            timer.IsEnabled = IsGameRunning;
            UpdateTimer();
        };
        Navigate(AppSection.Home);

        void UpdateTimer()
        {
            var elapsed = started.HasValue ? DateTime.UtcNow - started.Value : TimeSpan.Zero;
            ActiveGameTimerText = $"{(int)elapsed.TotalHours:00}:{elapsed.Minutes:00}:{elapsed.Seconds:00}";
        }
    }

    [RelayCommand]
    private void ToggleProfilePopup() => IsProfilePopupOpen = !IsProfilePopupOpen;

    [RelayCommand]
    private void Navigate(AppSection section)
    {
        SelectedSection = section;
        CurrentView = _pages[section];
    }
}
