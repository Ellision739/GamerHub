using GamerHub.Application.DTOs;
using Microsoft.Extensions.Logging;
using System.IO;

namespace GamerHub.UI.Services;

public sealed class LocalFolderScannerService(ILogger<LocalFolderScannerService> logger)
{
    private static readonly string[] IgnoredNames =
    [
        "unins", "setup", "dxsetup", "vc_redist", "vcredist", "createdump", "ueprereq",
        "crash", "unitycrash", "reporter", "dotnet", "install"
    ];

    public IEnumerable<DiscoveredGameDto> ScanDirectory(string root)
    {
        if (!Path.IsPathFullyQualified(root) || !Directory.Exists(root)) yield break;
        foreach (var dir in Directory.EnumerateDirectories(root, "*", new EnumerationOptions()))
        {
            var path = FindExecutable(dir);
            if (path is null) continue;
            yield return new DiscoveredGameDto
            {
                Title = Path.GetFileName(dir),
                ExecutableName = Path.GetFileNameWithoutExtension(path),
                ExecutablePath = path,
                Source = "Local"
            };
        }
    }

    public string? FindExecutable(string folder)
    {
        if (!Directory.Exists(folder)) return null;
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            MaxRecursionDepth = 5,
            AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System | FileAttributes.Hidden
        };
        try
        {
            return Directory.EnumerateFiles(folder, "*.exe", options)
                .Where(path => !IgnoredNames.Any(prefix =>
                    Path.GetFileName(path).StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
                .OrderByDescending(path => Path.GetFileName(path).EndsWith("-Win64-Shipping.exe", StringComparison.OrdinalIgnoreCase))
                .ThenBy(path => Path.GetFileName(path).Contains("launcher", StringComparison.OrdinalIgnoreCase))
                .ThenBy(path => path.Count(c => c == Path.DirectorySeparatorChar))
                .ThenBy(path => path, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Cannot scan {Folder}", folder);
            return null;
        }
    }
}
