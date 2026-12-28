using GamerHub.UI.ViewModels;
using System.IO;
using System.Windows.Input;

namespace GamerHub.UI.Services;

public readonly record struct CaptureShortcut(int VirtualKey = 0x77, ModifierKeys Modifiers = ModifierKeys.None)
{
    public static CaptureShortcut Default => new(0x77);
    public static CaptureShortcut OverlayDefault => new(0x79, ModifierKeys.Control);
    public static CaptureShortcut VideoDefault => new(0x78, ModifierKeys.Control);

    public static CaptureShortcut? FromKey(Key key, ModifierKeys modifiers)
    {
        if (key is Key.None or Key.Escape or Key.Tab or Key.System or Key.LeftCtrl or Key.RightCtrl
            or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin)
            return null;
        var vk = KeyInterop.VirtualKeyFromKey(key);
        return vk == 0 ? null : new CaptureShortcut(vk, modifiers);
    }

    public static Guid? FindGame(IEnumerable<GameCard> games, string? foregroundPath)
    {
        if (string.IsNullOrEmpty(foregroundPath)) return null;
        foreach (var card in games)
        {
            var game = card.Data;
            if (game.Hidden || game.MarkedRemoved || !Path.IsPathFullyQualified(game.ExecutablePath)) continue;
            if (string.Equals(game.ExecutablePath, foregroundPath, StringComparison.OrdinalIgnoreCase)
                && !GameDiscovery.IsUtility(game.Title, game.ExecutablePath)) return game.Id;
        }
        return null;
    }

    public override string ToString()
    {
        var keys = new List<string>();
        if (Modifiers.HasFlag(ModifierKeys.Control)) keys.Add("Ctrl");
        if (Modifiers.HasFlag(ModifierKeys.Alt)) keys.Add("Alt");
        if (Modifiers.HasFlag(ModifierKeys.Shift)) keys.Add("Shift");
        if (Modifiers.HasFlag(ModifierKeys.Windows)) keys.Add("Win");
        keys.Add(VirtualKey == 0x91 ? "Scroll Lock" : KeyInterop.KeyFromVirtualKey(VirtualKey).ToString());
        return string.Join(" + ", keys);
    }
}
