namespace GamerHub.UI.Services;

public interface IGameTrackerService
{
    event Action<string, bool> GameStatusChanged;

    List<string> TrackedExeNames { get; set; }
}