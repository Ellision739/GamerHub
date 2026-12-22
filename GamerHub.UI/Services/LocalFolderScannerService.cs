using GamerHub.Application.DTOs;
using Microsoft.Extensions.Logging;
using System.IO;
using System.Text.RegularExpressions;

namespace GamerHub.UI.Services;

public sealed class LocalFolderScannerService(ILogger<LocalFolderScannerService> logger)
{
    private static readonly string[] IgnoredNames =
    [
        "unins", "setup", "dxsetup", "vc_redist", "vcredist", "createdump", "ueprereq",
        "crash", "unitycrash", "reporter", "dotnet", "install", "windowsdesktop-runtime",
        "gdfinstall", "ue4prereq", "ue5prereq", "directx", "updater", "patcher", "cefsharp"
    ];

    public IEnumerable<DiscoveredGameDto> ScanDirectory(string root)
    {
        if (!Path.IsPathFullyQualified(root) || !Directory.Exists(root)) yield break;
        foreach (var dir in Directory.EnumerateDirectories(root, "*", new EnumerationOptions()))
        {
            var path = FindExecutable(dir);
            if (path is null) continue;
            var title = Regex.Replace(Path.GetFileName(dir), @"\s*\((?:19|20)\d{2}\)$|-(?:InsaneRamZes|RUNE|TENOKE|CODEX)$", "", RegexOptions.IgnoreCase)
                .Replace('.', ' ').Trim();
            if (title.Length == 0 || !LooksLikeGame(path, title)) continue;
            var bin = Directory.GetParent(path);
            string? launcher = null;
            if (bin?.Parent?.Name.Equals("Binaries", StringComparison.OrdinalIgnoreCase) == true &&
                bin.Parent.Parent is { } project && project.Parent is { } install &&
                (install.FullName + Path.DirectorySeparatorChar).StartsWith(dir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                var baseDir = install.FullName;
                var stub = Path.Combine(baseDir, Path.GetFileName(path));
                if (!File.Exists(stub)) stub = Path.Combine(baseDir, project.Name + ".exe");
                if (File.Exists(stub)) launcher = stub;
            }
            yield return new DiscoveredGameDto
            {
                Title = title,
                LaunchPath = launcher,
                ExecutableName = Path.GetFileNameWithoutExtension(path),
                ExecutablePath = path,
                Source = "Local"
            };
        }
    }

    private static bool LooksLikeGame(string path, string title)
    {
        var name = Path.GetFileNameWithoutExtension(path);
        if (Regex.IsMatch(name, @"^(?:notepad\+\+|telegram|node|python|msedge|chrome|code|sqlservr|rclone|loader|apphost|elevator|pycharm64)$", RegexOptions.IgnoreCase)) return false;
        if (path.Contains(@"\Binaries\Win", StringComparison.OrdinalIgnoreCase) ||
            name.EndsWith("-Shipping", StringComparison.OrdinalIgnoreCase) ||
            Directory.Exists(Path.Combine(Path.GetDirectoryName(path)!, name + "_Data"))) return true;

        // A shared disk can also contain editors, backup tools and development builds.
        var compact = Regex.Replace(title, @"[^\p{L}\d]", "");
        var exe = Regex.Replace(name, @"[^\p{L}\d]", "");
        return exe.Length >= 3 && (compact.Contains(exe, StringComparison.OrdinalIgnoreCase) ||
            exe.Equals(string.Concat(title.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => w[0])), StringComparison.OrdinalIgnoreCase));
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
                .Where(path => !Regex.IsMatch(Path.GetRelativePath(folder, path), @"(^|\\)(_.*?|Redist|Support|Toolkit|.* Toolkit|__Installer|Backup|DotNetCore|Engine)\\|(?:installer|setup|checker)\.exe$", RegexOptions.IgnoreCase))
                .Where(path => !IgnoredNames.Any(prefix =>
                    Path.GetFileName(path).StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
                .OrderByDescending(path => Path.GetFileName(path).EndsWith("-Win64-Shipping.exe", StringComparison.OrdinalIgnoreCase))
                .ThenByDescending(path => path.Contains(@"\Binaries\Win", StringComparison.OrdinalIgnoreCase))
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
