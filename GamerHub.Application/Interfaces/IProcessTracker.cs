namespace GamerHub.Application.Interfaces;

public interface IProcessTracker
{
    bool IsProcessRunning(string processName);
}