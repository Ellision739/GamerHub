using Microsoft.Extensions.Configuration;
using Microsoft.Win32;
using System.IO;
using System.Text.Json;

namespace GamerHub.UI.Services;

public sealed class Preferences
{
    public string Language { get; set; } = "ru";
    public string ScreenshotPath { get; set; } = "";
    public string Folder { get; set; } = "";
    public bool Steam { get; set; } = true;
    public bool Tray { get; set; } = true;
    public bool Rate { get; set; } = true;
    public CaptureShortcut Shortcut { get; set; } = CaptureShortcut.Default;
    public bool Capture { get; set; }
    public bool VideoCapture { get; set; } = true;
    public CaptureShortcut VideoShortcut { get; set; } = CaptureShortcut.VideoDefault;
    public bool Overlay { get; set; } = true;
    public CaptureShortcut OverlayShortcut { get; set; } = CaptureShortcut.OverlayDefault;
    public OverlayCorner OverlayCorner { get; set; } = OverlayCorner.TopRight;
    public bool ShowOverlayOnStart { get; set; }
    public bool CompactOverlay { get; set; } = true;
    public bool GameAudio { get; set; } = true;
    public int CoverScale { get; set; } = 100;
    public int AlbumScale { get; set; } = 100;
    public int PhotoScale { get; set; } = 100;
    public bool FavoritesFirst { get; set; }
    public int ShortcutVersion { get; set; }
    public bool Covers { get; set; } = true;

    public static Preferences Load(IConfiguration config, string root)
    {
        var path = Path.Combine(root, "preferences.json");
        if (File.Exists(path) && JsonSerializer.Deserialize<Preferences>(File.ReadAllText(path)) is { } saved)
        {
            if (saved.ShortcutVersion == 0 && saved.Shortcut == new CaptureShortcut(0x91))
                saved.Shortcut = CaptureShortcut.Default;
            // Preserve a previously assigned screenshot key on upgrade.
            if (saved.Capture && saved.Shortcut == saved.VideoShortcut)
                saved.VideoCapture = false;
            if ((saved.Capture && saved.Shortcut == saved.OverlayShortcut) ||
                (saved.VideoCapture && saved.VideoShortcut == saved.OverlayShortcut))
                saved.Overlay = false;
            if (!Enum.IsDefined(saved.OverlayCorner)) saved.OverlayCorner = OverlayCorner.TopRight;
            return saved;
        }
        return new Preferences
        {
            Folder = config["Library:GamesFolder"] ?? "",
            Steam = !string.Equals(config["Library:ScanSteam"], "false", StringComparison.OrdinalIgnoreCase)
        };
    }

    public void Save(string root)
    {
        var path = Path.Combine(root, "preferences.json");
        ShortcutVersion = 1;
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(this));
        File.Move(path + ".tmp", path, true);
    }

    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public static bool AutoStart
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue("GameJournal") is string;
        }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) key.SetValue("GameJournal", $"\"{Environment.ProcessPath}\" --tray");
            else key.DeleteValue("GameJournal", false);
        }
    }
}
