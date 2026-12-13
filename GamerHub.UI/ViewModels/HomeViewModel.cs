using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GamerHub.Domain.Entities;
using GamerHub.UI.Helpers;
using GamerHub.UI.Services;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;

namespace GamerHub.UI.ViewModels;

public partial class HomeViewModel : ObservableObject
{
    private Game? _game;

    [ObservableProperty] private string _gameTitle = "Загрузка…";
    [ObservableProperty] private string _gameStatusText = "Библиотека";
    [ObservableProperty] private string? _coverUrl;
    [ObservableProperty] private bool _isGameRunning;
    [ObservableProperty] private string _totalTimeText = "0 мин.";
    [ObservableProperty] private string _sessionsCountText = "0 запусков";
    [ObservableProperty] private string _averageSessionText = "0 мин.";
    [ObservableProperty] private string _lastPlayedText = "Никогда";

    public HomeViewModel(IGameTrackerService tracker)
    {
        tracker.GameChanged += UpdateDisplayedGame;
    }

    private void UpdateDisplayedGame(Game? game, DateTime? start)
    {
        _game = game;
        IsGameRunning = start.HasValue;
        LaunchGameCommand.NotifyCanExecuteChanged();
        GameTitle = game?.Title ?? "Игр пока нет";
        GameStatusText = IsGameRunning ? "Сейчас в игре" :
            game?.LastPlayedAt != null ? "Последняя игра" : "Библиотека";
        CoverUrl = string.IsNullOrWhiteSpace(game?.CoverUrl) ? null : game.CoverUrl;
        LastPlayedText = game?.LastPlayedAt?.ToLocalTime().ToString("g") ?? "Никогда";
        var total = TimeSpan.FromSeconds(game?.TotalPlayTimeSeconds ?? 0);
        TotalTimeText = TextFormatters.FormatTimeSpan(total);
        int count = game?.TotalSessionsCount ?? 0;
        SessionsCountText = $"{count} {TextFormatters.GetDeclension(count, "запуск", "запуска", "запусков")}";
        AverageSessionText = TextFormatters.FormatTimeSpan(count > 0 ? total / count : TimeSpan.Zero);
    }

    private bool CanLaunchGame() => _game != null && !IsGameRunning;

    [RelayCommand(CanExecute = nameof(CanLaunchGame))]
    private void LaunchGame()
    {
        var path = _game?.ExecutablePath;
        if (!File.Exists(path) || !path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show("Файл игры не найден. Проверьте путь к игре.", "GameJournal");
            return;
        }

        try
        {
            using var process = Process.Start(new ProcessStartInfo(path)
            {
                WorkingDirectory = Path.GetDirectoryName(path)!,
                UseShellExecute = false
            });
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException)
        {
            MessageBox.Show($"Не удалось запустить игру. {ex.Message}", "GameJournal");
        }
    }
}
