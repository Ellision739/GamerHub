using System.Diagnostics;
using System.Windows.Threading;

namespace GamerHub.UI.Services;

class GameTrackerService : IGameTrackerService
{
    private readonly DispatcherTimer _timer;
    private string _currentRunningExe = null;

    public List<string> TrackedExeNames { get; set; } = new List<string>();

    public event Action<string, bool> GameStatusChanged;

    public GameTrackerService()
    {
        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(3)
        };
        _timer.Tick += OnTimerTick;
        _timer.Start();
    }

    private void OnTimerTick(object sender, EventArgs e)
    {
        if (TrackedExeNames == null || !TrackedExeNames.Any())
            return;

        var runningProcesses = Process.GetProcesses()
                                      .Select(p => p.ProcessName)
                                      .ToHashSet(StringComparer.OrdinalIgnoreCase);

        string activeExe = TrackedExeNames.FirstOrDefault(exe => runningProcesses.Contains(exe));

        if (activeExe != _currentRunningExe)
        {
            _currentRunningExe = activeExe;

            bool isRunning = !string.IsNullOrEmpty(activeExe);

            GameStatusChanged?.Invoke(_currentRunningExe, isRunning);
        }
    }

    public string CheckActiveGame(IEnumerable<string> knownExeNames)
    {
        var running = Process.GetProcesses().Select(p => p.ProcessName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return knownExeNames.FirstOrDefault(exe => running.Contains(exe));
    }
}
