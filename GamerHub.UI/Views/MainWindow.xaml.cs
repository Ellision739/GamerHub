using GamerHub.UI.Services;
using GamerHub.UI.ViewModels;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace GamerHub.UI;

public partial class MainWindow : Window
{
    private readonly MainViewModel _model;
    private readonly JournalStore _store;
    private readonly Forms.NotifyIcon _tray;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private IntPtr _handle;
    private bool _registered;
    private bool _exit;
    private Play? _pending;

    public MainWindow(MainViewModel model, JournalStore store)
    {
        InitializeComponent();
        _model = model;
        _store = store;
        DataContext = model;
        model.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(model.SelectedSection)) PageScroll.ScrollToTop();
        };
        _timer.Tick += (_, _) =>
        {
            if (model.Started is not { } start) return;
            var elapsed = DateTime.UtcNow - start;
            model.ActiveGameTimerText = $"{(int)elapsed.TotalHours:00}:{elapsed.Minutes:00}:{elapsed.Seconds:00}";
        };
        _timer.Start();
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Открыть GameJournal", null, (_, _) => Restore());
        menu.Items.Add("Выход", null, (_, _) => ExitApp());
        _tray = new Forms.NotifyIcon
        {
            Text = "GameJournal", Icon = Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!),
            ContextMenuStrip = menu, Visible = true
        };
        _tray.DoubleClick += (_, _) => Restore();
        _tray.BalloonTipClicked += (_, _) =>
        {
            Restore();
            if (_pending is { } play) { _pending = null; model.RateCommand.Execute(play); }
        };
        model.RatingRequested += play =>
        {
            if (_exit || play.Entry.DurationSeconds < 5) return;
            _pending = play;
            _tray.ShowBalloonTip(5000, play.Game.Title, $"{play.Time} · Нажмите, чтобы оценить сеанс", Forms.ToolTipIcon.Info);
        };
        Closing += (_, args) =>
        {
            if (!_exit && model.Settings.Tray)
            {
                args.Cancel = true;
                Hide();
                _tray.ShowBalloonTip(2000, "GameJournal", "Учёт времени продолжается. Двойной щелчок откроет окно.", Forms.ToolTipIcon.Info);
            }
        };
        Closed += (_, _) =>
        {
            _exit = true;
            EnableCapture(false);
            _timer.Stop();
            _tray.Visible = false;
            var icon = _tray.Icon;
            _tray.Dispose();
            icon?.Dispose();
            menu.Dispose();
        };
    }

    public void Start(bool hidden)
    {
        _handle = new WindowInteropHelper(this).EnsureHandle();
        HwndSource.FromHwnd(_handle)?.AddHook(OnMessage);
        if (!EnableCapture(_model.Settings.Capture))
            _tray.ShowBalloonTip(3000, "GameJournal", "Ctrl + Alt + F10 уже занято", Forms.ToolTipIcon.Warning);
        if (!hidden) Show();
    }

    public void ExitApp() { _exit = true; Close(); }

    public void Restore()
    {
        if (_exit) return;
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
    }

    public bool EnableCapture(bool enable)
    {
        if (enable == _registered) return true;
        if (enable) return _registered = RegisterHotKey(_handle, 1, 0x4003, 0x79);
        UnregisterHotKey(_handle, 1);
        _registered = false;
        return true;
    }

    private IntPtr OnMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == 0x0312 && wParam == 1 && _model.Running is { } game)
        {
            handled = true;
            try
            {
                var foreground = GetForegroundWindow();
                GetWindowThreadProcessId(foreground, out var pid);
                using var process = Process.GetProcessById((int)pid);
                if (!string.Equals(process.MainModule?.FileName, _model.Featured?.Data.ExecutablePath, StringComparison.OrdinalIgnoreCase))
                    return 0;
                var area = Forms.Screen.FromHandle(foreground).Bounds;
                using var image = new Drawing.Bitmap(area.Width, area.Height);
                using (var graphics = Drawing.Graphics.FromImage(image))
                    graphics.CopyFromScreen(area.Location, Drawing.Point.Empty, area.Size);
                var path = Path.Combine(_store.ImageFolder(game), $"{DateTime.Now:yyyyMMdd-HHmmss-fff}.png");
                image.Save(path, Drawing.Imaging.ImageFormat.Png);
                _store.AddPhoto(game, path);
                _model.Reload();
                _tray.ShowBalloonTip(1500, "GameJournal", "Снимок сохранён", Forms.ToolTipIcon.Info);
            }
            catch (Exception ex) { _tray.ShowBalloonTip(3000, "GameJournal", ex.Message, Forms.ToolTipIcon.Error); }
        }
        return 0;
    }

    [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hwnd, int id);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
}
