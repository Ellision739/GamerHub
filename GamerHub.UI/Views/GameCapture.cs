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
    private bool _recording;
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
            if (_model.Settings.Capture && (_foreground != GetForegroundWindow() || _shortcutBusy ||
                (_model.Running != null && _captureGame == null))) RefreshCapture();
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
        EnableCapture(false);
        _handle = IntPtr.Zero;
    }

    public void BeginShortcutEdit()
    {
        _recording = true;
        _f8Timer.Stop();
        EnableCapture(false);
    }

    public void UpdateCapture()
    {
        _recording = false;
        RefreshCapture();
    }

    private Guid? ForegroundGame(IntPtr window)
    {
        if (window == IntPtr.Zero || App.Demo || !_model.Settings.Capture) return null;
        GetWindowThreadProcessId(window, out var pid);
        if (pid == 0 || pid == Environment.ProcessId) return null;
        return CaptureShortcut.FindGame(_model.Games, ProcessTracker.ExecutablePath(pid));
    }

    private void RefreshCapture()
    {
        if (_exit || _recording || _handle == IntPtr.Zero) return;
        _foreground = GetForegroundWindow();
        _captureGame = ForegroundGame(_foreground);
        var shortcut = _model.Settings.Shortcut;
        var busy = !EnableCapture(_captureGame.HasValue, shortcut);
        if (busy && !_shortcutBusy)
            _tray.ShowBalloonTip(3000, "GameJournal", T($"Клавиша {shortcut} занята. Выберите другую в настройках.",
                $"{shortcut} is in use. Choose another shortcut in Settings."), Forms.ToolTipIcon.Warning);
        _shortcutBusy = busy;
        if (_registered == CaptureShortcut.Default)
        {
            if (!_f8Timer.IsEnabled) _f8Down = false;
            _f8Timer.Start();
        }
        else _f8Timer.Stop();
    }

    public bool EnableCapture(bool enable, CaptureShortcut shortcut = default)
    {
        if (enable && _registered == shortcut) return true;
        if (_registered != null) UnregisterHotKey(_handle, 1);
        _registered = null;
        if (!enable) return true;
        if (!RegisterHotKey(_handle, 1, 0x4000 | (uint)shortcut.Modifiers, (uint)shortcut.VirtualKey)) return false;
        _registered = shortcut;
        return true;
    }

    private IntPtr OnMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == 0x0312 && wParam == 1 && _registered is { } shortcut &&
            ((lParam.ToInt64() >> 16) & 0xffff) == shortcut.VirtualKey &&
            (lParam.ToInt64() & 0x0f) == (int)shortcut.Modifiers)
        {
            handled = true;
            if (shortcut == CaptureShortcut.Default) _f8Down = true;
            CaptureFrame();
        }
        return 0;
    }

    private void CheckF8()
    {
        // Some games swallow WM_HOTKEY. Check just F8, only while registered over a verified game.
        if (_registered != CaptureShortcut.Default || _recording || _exit) return;
        if (_foreground != GetForegroundWindow()) { RefreshCapture(); return; }
        bool down = GetAsyncKeyState(CaptureShortcut.Default.VirtualKey) < 0;
        var pressed = down && !_f8Down;
        _f8Down = down;
        if (pressed && Keyboard.Modifiers == ModifierKeys.None) CaptureFrame();
    }

    private void CaptureFrame()
    {
        if (_exit || _recording || _captureGame is not { } game || _registered != _model.Settings.Shortcut) return;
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
            using (var graphics = Drawing.Graphics.FromImage(image))
                graphics.CopyFromScreen(area.Location, Drawing.Point.Empty, area.Size);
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
