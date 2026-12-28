using GamerHub.Infrastructure.Services;
using GamerHub.UI.Services;
using GamerHub.UI.ViewModels;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Threading;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace GamerHub.UI;

public partial class MainWindow
{
    private CaptureShortcut? _registered;
    private CaptureShortcut? _registeredVideo;
    private bool _videoBusy;
    private bool _editingShortcut;
    private IntPtr _foreground;
    private Guid? _captureGame;
    private bool _shortcutBusy;
    private readonly DispatcherTimer _f8Timer = new() { Interval = TimeSpan.FromMilliseconds(24) };
    private bool _f8Down;
    private long? _lastShot;
    private IntPtr _focusHook;
    private ForegroundChanged? _onFocus;

    private void StartCapture()
    {
        // Only foreground changes, delivered on our dispatcher outside the game process.
        const uint foregroundEvent = 3;
        _onFocus = (_, _, _, _, _, _, _) => Dispatcher.InvokeAsync(RefreshCapture, DispatcherPriority.Input);
        _focusHook = SetWinEventHook(foregroundEvent, foregroundEvent, IntPtr.Zero, _onFocus, 0, 0, 0);
        _f8Timer.Tick += (_, _) => CheckF8();
        _timer.Tick += (_, _) =>
        {
            // Recover from missed focus events, startup races and temporary shortcut conflicts.
            CheckVideoWindow();
            if ((_model.Settings.Capture || _model.Settings.VideoCapture || _model.Settings.Overlay) &&
                (_foreground != GetForegroundWindow() || _shortcutBusy || _videoBusy || _overlayBusy ||
                (_model.Running != null && _captureGame == null))) RefreshCapture();
            else RefreshOverlay();
        };
        _model.PropertyChanged += (_, e) =>
        {
            if (string.IsNullOrEmpty(e.PropertyName)) RefreshCapture();
        };
        RefreshCapture();
    }

    private void StopCapture()
    {
        if (_focusHook != IntPtr.Zero) UnhookWinEvent(_focusHook);
        _focusHook = IntPtr.Zero;
        _f8Timer.Stop();
        ClearShortcuts();
        _panel?.Close();
        _panel = null;
        _handle = IntPtr.Zero;
    }

    public void BeginShortcutEdit()
    {
        EndOverlayPreview();
        _editingShortcut = true;
        _f8Timer.Stop();
        ClearShortcuts();
    }

    public void UpdateCapture()
    {
        _overlayFailed = false;
        _editingShortcut = false;
        RefreshCapture();
    }

    private Guid? ForegroundGame(IntPtr window)
    {
        if (window == IntPtr.Zero || App.Demo || !(_model.Settings.Capture || _model.Settings.VideoCapture || _model.Settings.Overlay)) return null;
        GetWindowThreadProcessId(window, out var pid);
        if (pid == 0 || pid == Environment.ProcessId) return null;
        return CaptureShortcut.FindGame(_model.Games, ProcessTracker.ExecutablePath(pid));
    }

    private void RefreshCapture()
    {
        if (_exit || _editingShortcut || _handle == IntPtr.Zero) return;
        _foreground = GetForegroundWindow();
        _captureGame = ForegroundGame(_foreground);
        var settings = _model.Settings;
        var shot = settings.Capture && _captureGame.HasValue;
        var video = settings.VideoCapture && (_captureGame.HasValue || _videoStop != null);
        UpdateShortcut(1, ref _registered, ref _shortcutBusy, shot ? settings.Shortcut : null);
        UpdateShortcut(2, ref _registeredVideo, ref _videoBusy, video ? settings.VideoShortcut : null);
        UpdateShortcut(3, ref _registeredOverlay, ref _overlayBusy,
            settings.Overlay && _captureGame.HasValue ? settings.OverlayShortcut : null);
        RefreshOverlay();
        if (_registered == CaptureShortcut.Default)
        {
            if (!_f8Timer.IsEnabled) _f8Down = false;
            _f8Timer.Start();
        }
        else _f8Timer.Stop();
    }

    private void ClearShortcuts()
    {
        Register(1, ref _registered, null);
        Register(2, ref _registeredVideo, null);
        Register(3, ref _registeredOverlay, null);
    }

    private bool Register(int id, ref CaptureShortcut? current, CaptureShortcut? next)
    {
        if (current == next) return true;
        if (current != null) UnregisterHotKey(_handle, id);
        current = null;
        if (next is not { } shortcut) return true;
        if (!RegisterHotKey(_handle, id, 0x4000 | (uint)shortcut.Modifiers, (uint)shortcut.VirtualKey)) return false;
        current = shortcut;
        return true;
    }

    private void UpdateShortcut(int id, ref CaptureShortcut? current, ref bool busy, CaptureShortcut? next)
    {
        var failed = !Register(id, ref current, next);
        if (failed && !busy)
        {
            _pending = null;
            _tray.ShowBalloonTip(3000, "GameJournal", T($"Клавиша {next} занята. Выберите другую в настройках.",
                $"{next} is in use. Choose another shortcut in Settings."), Forms.ToolTipIcon.Warning);
        }
        busy = failed;
    }

    public void ValidateShortcuts(CaptureShortcut? shot, CaptureShortcut? video, CaptureShortcut? overlay = null)
    {
        var keys = new[] { shot, video, overlay }.OfType<CaptureShortcut>().ToArray();
        if (keys.Distinct().Count() != keys.Length)
            throw new InvalidOperationException(T("Назначьте разные клавиши для снимков, видео и оверлея.", "Use separate shortcuts for screenshots, video and the overlay."));
        if (_videoStop != null && video != _registeredVideo)
            throw new InvalidOperationException(T("Сначала завершите запись видео.", "Stop the recording first."));
        ClearShortcuts();
        try
        {
            foreach (var key in keys)
                if (!Register(1, ref _registered, key))
                    throw new InvalidOperationException(T($"Клавиша {key} занята.", $"{key} is in use."));
        }
        finally { ClearShortcuts(); UpdateCapture(); }
    }

    private IntPtr OnMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg != 0x0312) return 0;
        var registered = wParam switch { 1 => _registered, 2 => _registeredVideo, 3 => _registeredOverlay, _ => null };
        if (registered is { } shortcut &&
            ((lParam.ToInt64() >> 16) & 0xffff) == shortcut.VirtualKey &&
            (lParam.ToInt64() & 0x0f) == (int)shortcut.Modifiers)
        {
            handled = true;
            if (wParam == 3) { ToggleOverlay(); return 0; }
            if (wParam == 2) { ToggleVideo(); return 0; }
            if (shortcut == CaptureShortcut.Default) _f8Down = true;
            CaptureFrame();
        }
        return 0;
    }

    private void CheckF8()
    {
        // Some games swallow WM_HOTKEY. Check just F8, only while registered over a verified game.
        if (_registered != CaptureShortcut.Default || _editingShortcut || _exit) return;
        if (_foreground != GetForegroundWindow()) { RefreshCapture(); return; }
        bool down = GetAsyncKeyState(CaptureShortcut.Default.VirtualKey) < 0;
        var pressed = down && !_f8Down;
        _f8Down = down;
        if (pressed && Keyboard.Modifiers == ModifierKeys.None) CaptureFrame();
    }

    private void CaptureFrame()
    {
        if (_exit || _editingShortcut || _captureGame is not { } game || _registered != _model.Settings.Shortcut) return;
        try
        {
            var foreground = GetForegroundWindow();
            if (foreground != _foreground || ForegroundGame(foreground) != game) { RefreshCapture(); return; }
            // The Windows notification and the F8 fallback can describe the same press.
            var now = Environment.TickCount64;
            if (_lastShot is { } last && now - last < 300) return;
            _lastShot = now;
            var area = Forms.Screen.FromHandle(foreground).Bounds;
            using var image = new Drawing.Bitmap(area.Width, area.Height);
            var restoreOverlay = _panel?.IsVisible == true;
            try
            {
                if (restoreOverlay)
                {
                    _panel!.Hide();
                    DwmFlush();
                }
                if (GetForegroundWindow() != foreground) return;
                using var graphics = Drawing.Graphics.FromImage(image);
                graphics.CopyFromScreen(area.Location, Drawing.Point.Empty, area.Size);
            }
            finally
            {
                if (restoreOverlay) RefreshOverlay();
            }
            if (GetForegroundWindow() != foreground) return;
            var path = Path.Combine(_store.ImageFolder(game), $"{DateTime.Now:yyyyMMdd-HHmmss-fff}.png");
            image.Save(path, Drawing.Imaging.ImageFormat.Png);
            var id = _store.AddPhoto(game, path);
            _model.Reload();
            Dispatcher.InvokeAsync(() =>
            {
                if (_exit) return;
                Views.Dialogs.NameItem(T("Название снимка", "Name your screenshot"), Path.GetFileNameWithoutExtension(path), name =>
                {
                    _store.RenamePhoto(id, name);
                    _model.Reload();
                }, capture: true);
            });
        }
        catch (Exception ex) { _tray.ShowBalloonTip(3000, "GameJournal", ex.Message, Forms.ToolTipIcon.Error); }
    }

    private delegate void ForegroundChanged(IntPtr hook, uint type, IntPtr window, int obj, int child, uint thread, uint time);
    [DllImport("user32.dll")] private static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module,
        ForegroundChanged callback, uint process, uint thread, uint flags);
    [DllImport("user32.dll")] private static extern bool UnhookWinEvent(IntPtr hook);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hwnd, int id);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
}
