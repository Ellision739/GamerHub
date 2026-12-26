using GamerHub.Application.Interfaces;
using Microsoft.Win32.SafeHandles;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace GamerHub.Infrastructure.Services;

public sealed class ProcessTracker : IProcessTracker
{
    private const uint QueryLimitedInformation = 0x1000;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern SafeProcessHandle OpenProcess(uint access, bool inherit, uint processId);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool QueryFullProcessImageName(SafeProcessHandle process, uint flags,
        StringBuilder path, ref int length);

    // Reading the module list requires more access than asking Windows for the executable path.
    private static string? ImagePath(uint pid, out bool denied)
    {
        denied = false;
        using var handle = OpenProcess(QueryLimitedInformation, false, pid);
        if (!handle.IsInvalid)
        {
            var path = new StringBuilder(512);
            int length = path.Capacity;
            if (QueryFullProcessImageName(handle, 0, path, ref length)) return path.ToString();
            if (Marshal.GetLastWin32Error() == 122) // ERROR_INSUFFICIENT_BUFFER
            {
                length = path.EnsureCapacity(32768);
                if (QueryFullProcessImageName(handle, 0, path, ref length)) return path.ToString();
            }
        }
        denied = Marshal.GetLastWin32Error() == 5; // ERROR_ACCESS_DENIED
        return null;
    }

    // Screenshots always require the full path, even if a game was identified by its window.
    public static string? ExecutablePath(uint pid) => ImagePath(pid, out _);

    public static bool MatchesPath(uint pid, string expected) =>
        string.Equals(ExecutablePath(pid), expected, StringComparison.OrdinalIgnoreCase);

    internal static string? Match(string[] candidates, string? actual, bool denied, bool hasWindow)
    {
        if (actual != null)
            return candidates.FirstOrDefault(path => string.Equals(path, actual, StringComparison.OrdinalIgnoreCase));

        // Only use a unique, distinctive executable name when Windows explicitly denies path access.
        if (!denied || !hasWindow || candidates.Length != 1) return null;
        var name = Path.GetFileNameWithoutExtension(candidates[0]);
        if (name.Length < 5 || new[] { "launcher", "start", "client", "shipping", "game-win64-shipping", "server", "player" }
            .Contains(name, StringComparer.OrdinalIgnoreCase)) return null;
        return candidates[0];
    }

    public string? FindRunningGame(IReadOnlyCollection<string> executablePaths)
    {
        if (executablePaths.Count == 0) return null;
        var names = executablePaths.GroupBy(path => Path.GetFileNameWithoutExtension(path), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.ToArray(), StringComparer.OrdinalIgnoreCase);
        var running = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    if (!names.TryGetValue(process.ProcessName, out var candidates)) continue;
                    var actual = ImagePath((uint)process.Id, out bool denied);
                    if (Match(candidates, actual, denied, denied && process.MainWindowHandle != IntPtr.Zero) is { } path)
                        running.Add(path);
                }
                catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or NotSupportedException)
                {
                    // A process may have exited between enumeration and lookup.
                }
            }
        }
        return executablePaths.FirstOrDefault(running.Contains);
    }
}
