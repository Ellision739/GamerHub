using GamerHub.UI.Services;
using GamerHub.UI.ViewModels;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Input;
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
    private bool _exit;
    private Play? _pending;

    public MainWindow(MainViewModel model, JournalStore store)
    {
        InitializeComponent();
        _ = new Views.MiddleScroll(this);
        var icon = new IconBitmapDecoder(new Uri("pack://application:,,,/GameJournal;component/Resources/Icons/app_icon.ico"),
            BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        Brand.Source = icon.Frames.MaxBy(frame => frame.PixelWidth);
        _model = model;
        _store = store;
        DataContext = model;
        PreviewMouseDown += (_, e) =>
        {
            if (e.ChangedButton == MouseButton.XButton1) e.Handled = model.GoBack();
        };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.BrowserBack || (e.SystemKey == Key.Left && Keyboard.Modifiers == ModifierKeys.Alt))
            {
                e.Handled = model.GoBack();
                return;
            }
            if (e.Key != Key.F || Keyboard.Modifiers != ModifierKeys.Control) return;
            var search = model.SelectedSection switch
            {
                AppSection.Library => LibraryPage.Search,
                AppSection.Gallery => GalleryPage.Search,
                _ => null
            };
            if (search == null) return;
            e.Handled = true;
            search.StartSearch();
        };
        UpdateReviewButton();
        model.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(model.SelectedSection)) UpdateReviewButton();
            if (e.PropertyName is nameof(model.SelectedSection) or nameof(model.ActiveList) or nameof(model.Album)) PageScroll.ScrollToTop();
        };
        _timer.Tick += (_, _) =>
        {
            if (_reviewDate != DateTime.Today) { UpdateReviewButton(); model.RefreshDay(); }
            if (model.Started is not { } start) return;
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
        EndRecording.Click += (_, _) => StopVideo();
        _stopVideo.Click += (_, _) => StopVideo();
        menu.Items.Add(_stopVideo);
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
            else if (_videoStop != null)
            {
                args.Cancel = true;
                FinishVideoAndExit();
            }
        };
        Closed += (_, _) =>
        {
            _exit = true;
            StopCapture();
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
        StartCapture();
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
}
