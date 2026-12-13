using System.IO;
using System.Text.RegularExpressions;

namespace GamerHub.UI.Services;

public static class GameDiscovery
{
    public static string Key(string file) => Path.GetFullPath(file).TrimEnd('\\');

    public static bool IsUtility(string title, string file)
    {
        var exe = Path.GetFileNameWithoutExtension(file);
        return Regex.IsMatch(title, @"^(SteamVR|Steamworks Common Redistributables|Spacewar|OBS Studio|Telegram Desktop|Steam Linux Runtime|Proton \d+)$", RegexOptions.IgnoreCase)
            || Regex.IsMatch(exe, @"^(telegram|notepad\+\+|node|python|msedge|chrome|code|sqlservr|rclone|loader|apphost|elevator|pycharm64|obs-amf-test|backupToUrl|fbxtogranny|deltapatcher|gdfinstall|steamworksexample|removeusbhelper|.*setup|.*installer|adobe photoshop.*)$", RegexOptions.IgnoreCase)
            || Regex.IsMatch(file, @"[\\/]bin[\\/]Debug[\\/]net\d[^\\/]*[\\/]Lab\d+\.exe$", RegexOptions.IgnoreCase);
    }
}
