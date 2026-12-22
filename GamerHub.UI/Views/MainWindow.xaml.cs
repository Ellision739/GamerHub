using GamerHub.UI.Services;
using GamerHub.UI.ViewModels;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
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
    private CaptureShortcut? _registered;
    private bool _exit;
    private IntPtr _foreground;
    private Guid? _lastGame;
    private bool _recording;
    private Play? _pending;

    public MainWindow(MainViewModel model, JournalStore store)
    {
        InitializeComponent();
        var icon = new IconBitmapDecoder(new Uri("pack://application:,,,/GamerHub.UI;component/Resources/Icons/app_icon.ico"),
            BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        Brand.Source = icon.Frames.MaxBy(frame => frame.PixelWidth);
        _model = model;
        _store = store;
        DataContext = model;
        UpdateReviewButton();
        model.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(model.SelectedSection)) UpdateReviewButton();
            if (e.PropertyName is nameof(model.SelectedSection) or nameof(model.ActiveList) or nameof(model.Album)) PageScroll.ScrollToTop();
        };
        _timer.Tick += (_, _) =>
        {
            if (_reviewDate != DateTime.Today) UpdateReviewButton();
            if (model.Started is not { } start) return;
            if (model.Settings.Capture && !_recording && GetForegroundWindow() != _foreground)
                UpdateCapture();
            var elapsed = DateTime.UtcNow - start;
            model.ActiveGameTimerText = $"{(int)elapsed.TotalHours:00}:{elapsed.Minutes:00}:{elapsed.Seconds:00}";
        };
        _timer.Start();
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add(T("Открыть GameJournal", "Open GameJournal"), null, (_, _) => Restore());
        menu.Items.Add(T("Выход", "Quit"), null, (_, _) => ExitApp());
        model.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == "" && !_exit)
            {
                UpdateReviewButton();
                menu.Items[0].Text = T("Открыть GameJournal", "Open GameJournal");
                menu.Items[1].Text = T("Выход", "Quit");
            }
        };
        _tray = new Forms.NotifyIcon
        {
            Text = "GameJournal", Icon = Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!),
            ContextMenuStrip = menu, Visible = !App.Demo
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
            _tray.ShowBalloonTip(5000, play.Game.Title, (Locale.English ? $"{play.Time} · Click to rate this session" : $"{play.Time} · Нажмите, чтобы оценить сеанс"), Forms.ToolTipIcon.Info);
        };
        Closing += (_, args) =>
        {
            if (!model.FlushNote()) { args.Cancel = true; _exit = false; return; }
            if (!_exit && !App.Demo && model.Settings.Tray)
            {
                args.Cancel = true;
                Hide();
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

    private DateTime _reviewDate;

    private void UpdateReviewButton()
    {
        _reviewDate = DateTime.Today;
        Recap.Visibility = YearReview.AvailableYear(_reviewDate).HasValue
            && _model.SelectedSection is AppSection.Home or AppSection.Statistics
            ? Visibility.Visible : Visibility.Collapsed;
        Recap.ToolTip = App.Demo ? T("Пример на демонстрационных данных", "Preview using sample data") : null;
    }

    private void ReviewYear(object sender, RoutedEventArgs e)
    {
        UpdateReviewButton();
        if (YearReview.AvailableYear(_reviewDate) is not int year) return;
        var review = App.Demo ? YearReview.Preview(year)
            : new YearReview(year, _model.VisibleHistory, _model.Games, _model.Photos);
        new Views.YearStories(this, review).ShowDialog();
    }

    public void Start(bool hidden)
    {
        _handle = new WindowInteropHelper(this).EnsureHandle();
        HwndSource.FromHwnd(_handle)?.AddHook(OnMessage);
        UpdateCapture();
        _model.PropertyChanged += (_, e) =>
        {
            if (!_exit && _lastGame != _model.Running) UpdateCapture();
        };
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

    public void BeginShortcutEdit()
    {
        _recording = true;
        EnableCapture(false);
    }

    private bool IsGameWindow(IntPtr handle)
    {
        if (handle == IntPtr.Zero || _model.Running == null || _model.Featured is not { } active) return false;
        try
        {
            GetWindowThreadProcessId(handle, out var pid);
            using var process = Process.GetProcessById((int)pid);
            return string.Equals(process.MainModule?.FileName, GameDiscovery.Key(active.Data.ExecutablePath), StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ArgumentException or System.ComponentModel.Win32Exception or InvalidOperationException or NotSupportedException)
        {
            return false;
        }
    }

    public void UpdateCapture()
    {
        _recording = false;
        _lastGame = _model.Running;
        _foreground = GetForegroundWindow();
        if (!EnableCapture(_model.Settings.Capture && IsGameWindow(_foreground), _model.Settings.Shortcut))
            _tray.ShowBalloonTip(3000, "GameJournal", (Locale.English ? $"{_model.Settings.Shortcut} is in use" : $"Клавиша {_model.Settings.Shortcut} занята"), Forms.ToolTipIcon.Warning);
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
        if (msg == 0x0312 && wParam == 1 && _model.Running is { } game)
        {
            handled = true;
            try
            {
                var foreground = GetForegroundWindow();
                if (!IsGameWindow(foreground)) { UpdateCapture(); return 0; }
                var area = Forms.Screen.FromHandle(foreground).Bounds;
                using var image = new Drawing.Bitmap(area.Width, area.Height);
                using (var graphics = Drawing.Graphics.FromImage(image))
                    graphics.CopyFromScreen(area.Location, Drawing.Point.Empty, area.Size);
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
        return 0;
    }

    [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hwnd, int id);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
}
