namespace GamerHub.Application.Interfaces;

public interface IProcessTracker
{
    string? FindRunningGame(IReadOnlyCollection<string> executablePaths);
}
