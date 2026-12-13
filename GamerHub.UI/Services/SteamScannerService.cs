using GamerHub.Application.DTOs;
using Microsoft.Win32;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;

namespace GamerHub.UI.Services;

public class SteamScannerService
{
    private readonly ILogger<SteamScannerService> _logger;

    private readonly LocalFolderScannerService _local;
    public SteamScannerService(ILogger<SteamScannerService> logger, LocalFolderScannerService local)
    {
        _logger = logger;
        _local = local;
    }

    public IEnumerable<DiscoveredGameDto> ScanSteamGames()
    {
        var games = new List<DiscoveredGameDto>();

        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
        if (key?.GetValue("SteamPath") is not string steamPath) return games;

        string appsPath = Path.Combine(steamPath, "steamapps");
        var steamAppsFolders = GetSteamAppsFolders(appsPath);

        foreach (var currentAppsFolder in steamAppsFolders)
        {
            if (!Directory.Exists(currentAppsFolder)) continue;
            string commonPath = Path.Combine(currentAppsFolder, "common");

            foreach (var file in Directory.GetFiles(currentAppsFolder, "appmanifest_*.acf"))
            {
                var lines = File.ReadAllLines(file);
                string appId = "", name = "", installDir = "";

                foreach (var line in lines)
                {
                    if (line.Contains("\"appid\"")) appId = ExtractValue(line);
                    if (line.Contains("\"name\"")) name = ExtractValue(line);
                    if (line.Contains("\"installdir\"")) installDir = ExtractValue(line);
                }

                _logger?.LogDebug("Parsed manifest {File}: appId='{AppId}', name='{Name}', installdir='{InstallDir}'", file, appId, name, installDir);

                if (!string.IsNullOrEmpty(appId) && !string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(installDir)
                    && Path.GetFileName(installDir) == installDir && installDir is not "." and not "..")
                {
                    if (appId is "480" or "228980" or "250820" or "1905180" || GameDiscovery.IsUtility(name, "")) continue;
                    string gameFolderPath = Path.Combine(commonPath, installDir);

                    var fullExePath = _local.FindExecutable(gameFolderPath);
                    if (fullExePath is null) continue;
                    var realExeName = Path.GetFileNameWithoutExtension(fullExePath);

                    _logger?.LogDebug("Found executable for '{Name}': {Exe} (Path='{Path}')", name, realExeName, fullExePath);

                    var dto = new DiscoveredGameDto
                    {
                        Title = name,
                        ExecutableName = realExeName,
                        ExecutablePath = fullExePath,
                        CoverUrl = $"https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/{appId}/library_600x900.jpg",
                        Source = "Steam"
                    };

                    games.Add(dto);
                }
            }

        }

        return games;
    }

    private string ExtractValue(string line)
    {
        // Извлекаем вторую строку в кавычках: например, "name" "Cuphead" -> возвращаем Cuphead
        var matches = Regex.Matches(line, "\"([^\"]*)\"");
        if (matches.Count >= 2)
        {
            return matches[1].Groups[1].Value;
        }
        return string.Empty;
    }

    private IEnumerable<string> GetSteamAppsFolders(string mainSteamAppsPath)
    {
        var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Path.GetFullPath(mainSteamAppsPath) };
        string vdfPath = Path.Combine(mainSteamAppsPath, "libraryfolders.vdf");

        if (File.Exists(vdfPath))
        {
            foreach (var line in File.ReadAllLines(vdfPath))
            {
                if (line.Contains("\"path\""))
                {
                    string pathValue = ExtractValue(line).Replace(@"\\", @"\");
                    string extraApps = Path.Combine(pathValue, "steamapps");
                    if (Directory.Exists(extraApps))
                    {
                        folders.Add(Path.GetFullPath(extraApps));
                    }
                }
            }
        }
        return folders;
    }
}