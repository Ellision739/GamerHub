using GamerHub.UI.Services;
using GamerHub.UI.Views;
using System.Runtime.InteropServices;
using Forms = System.Windows.Forms;

namespace GamerHub.UI;

public partial class MainWindow
{
    private readonly OverlaySession _hud = new();
    private SessionOverlay? _panel;
    private CaptureShortcut? _registeredOverlay;
    private bool _overlayBusy;
    private bool _overlayFailed;
    private long? _recordingSince;
    private OverlayDemo? _preview;

    private sealed record OverlayDemo(long Start, OverlayCorner Corner, bool Collapse, CaptureShortcut Key,
        CaptureShortcut? Photo, CaptureShortcut? Movie);

    public void PreviewOverlay(OverlayCorner corner, bool collapse, CaptureShortcut key,
        CaptureShortcut? photo, CaptureShortcut? movie)
    {
        _overlayFailed = false;
        _preview = new(Environment.TickCount64, corner, collapse, key, photo, movie);
        RefreshOverlay();
    }

    public void EndOverlayPreview()
    {
        if (_preview == null) return;
        _preview = null;
        _panel?.Hide();
    }

    private void ToggleOverlay()
    {
        if (_exit || _editingShortcut || _captureGame == null || _foreground != GetForegroundWindow()
            || ForegroundGame(_foreground) != _captureGame) return;
        _hud.Toggle(Environment.TickCount64);
        RefreshOverlay();
    }

    private void RefreshOverlay()
    {
        if (_exit || _handle == 0 || _overlayFailed) return;
        var now = Environment.TickCount64;
        var focused = GetForegroundWindow();
        var p = _model.Settings;
        bool visible = _hud.Update(_captureGame, _model.Running, p.Overlay, p.ShowOverlayOnStart, now);
        try
        {
            if (_preview is { } demo)
            {
                long age = now - demo.Start;
                if (age < 12000 && focused == _handle && IsVisible)
                {
                    var seconds = age / 1000;
                    var sample = new OverlayFrame(_model.Featured, 2534 + seconds, 5080 + seconds, 74520 + seconds, DateTime.Now, null,
                        demo.Photo, demo.Movie, demo.Key, true);
                    ShowPanel(_handle, demo.Corner, demo.Collapse && age >= OverlaySession.ExpandedMs, sample);
                    return;
                }
                EndOverlayPreview();
            }

            if (!visible || focused != _foreground || _registeredOverlay == null || _editingShortcut ||
                _model.Games.FirstOrDefault(g => g.Id == _captureGame) is not { } game)
            {
                if (_panel?.IsVisible == true) _panel.Hide();
                return;
            }

            var start = _model.Running == game.Id ? _model.Started : null;
            var utc = DateTime.UtcNow;
            var compact = _hud.Compact(p.CompactOverlay, now);
            var (elapsed, today, total) = compact
                ? (OverlaySession.Elapsed(start, utc), 0L, 0L)
                : OverlaySession.Times(game, start, utc);
            long? recording = _recordingSince is long since && _videoWindow == focused
                ? (now - since) / 1000 : null;
            var frame = new OverlayFrame(game, start.HasValue ? elapsed : null,
                today, total, utc.ToLocalTime(), recording, _registered, _registeredVideo, p.OverlayShortcut, false);
            ShowPanel(focused, p.OverlayCorner, compact, frame);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or COMException)
        {
            _overlayFailed = true;
            _panel?.Hide();
            _tray.ShowBalloonTip(3000, T("Игровой оверлей", "In-game overlay"), ex.Message, Forms.ToolTipIcon.Warning);
        }
    }

    private void ShowPanel(nint target, OverlayCorner corner, bool compact, OverlayFrame frame)
    {
        _panel ??= new SessionOverlay();
        if (GetForegroundWindow() == target) _panel.Present(target, corner, compact, frame);
        else _panel.Hide();
    }

    [DllImport("dwmapi.dll")] private static extern int DwmFlush();
}
