using GamerHub.Application.Interfaces;
using System.ComponentModel;
using System.Diagnostics;

namespace GamerHub.Infrastructure.Services;

public sealed class ProcessTracker : IProcessTracker
{
    public string? FindRunningGame(IReadOnlyCollection<string> executablePaths)
    {
        if (executablePaths.Count == 0) return null;
        var names = executablePaths.Select(Path.GetFileNameWithoutExtension)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var running = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    if (names.Contains(process.ProcessName) && process.MainModule?.FileName is { } path)
                        running.Add(path);
                }
                catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or NotSupportedException)
                {
                    // The process may have exited or may be inaccessible.
                }
            }
        }
        return executablePaths.FirstOrDefault(running.Contains);
    }
}
