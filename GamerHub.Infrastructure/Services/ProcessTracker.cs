using GamerHub.Application.Interfaces;
using System.Diagnostics;

namespace GamerHub.Infrastructure.Services;

public class ProcessTracker : IProcessTracker
{
    public bool IsProcessRunning(string processName)
    {
        if (string.IsNullOrWhiteSpace(processName))
            return false;

        var cleanName = Path.GetFileNameWithoutExtension(processName);
        return Process.GetProcessesByName(cleanName).Length > 0;
    }
}