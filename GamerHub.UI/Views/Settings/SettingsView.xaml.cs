using GamerHub.UI.Services;
using GamerHub.UI.ViewModels;
using Microsoft.Win32;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace GamerHub.UI.Views.Settings;

public partial class SettingsView : UserControl
{
    private CaptureShortcut _shortcut;
    private readonly System.Windows.Threading.DispatcherTimer _feedbackTimer = new() { Interval = TimeSpan.FromSeconds(2.5) };
    private void BeginRecording(object sender, KeyboardFocusChangedEventArgs e)
    {
        ((MainWindow)Window.GetWindow(this)).BeginShortcutEdit();
        Shortcut.Text = T("Нажмите клавиши…", "Press a shortcut…");
    }

    private void EndRecording(object sender, KeyboardFocusChangedEventArgs e)
    {
        Shortcut.Text = _shortcut.ToString();
        (Window.GetWindow(this) as MainWindow)?.UpdateCapture();
    }

    private void RecordKey(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key == Key.Tab) return;
        e.Handled = true;
        if (key == Key.Escape) { Capture.Focus(); return; }
        if (CaptureShortcut.FromKey(key, Keyboard.Modifiers) is not { } shortcut) return;
        _shortcut = shortcut;
        Shortcut.Text = shortcut.ToString();
        Capture.IsChecked = true;
        Capture.Focus();
    }

    private void BrowseShots(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = T("Куда сохранять снимки", "Choose a screenshot folder"), InitialDirectory = ShotPath.Text };
        if (dialog.ShowDialog() == true) ShotPath.Text = dialog.FolderName;
    }

    private MainViewModel Model => (MainViewModel)DataContext;
    public SettingsView()
    {
        InitializeComponent();
        _feedbackTimer.Tick += (_, _) => { _feedbackTimer.Stop(); Feedback.Text = ""; };
        Unloaded += (_, _) => { _feedbackTimer.Stop(); _connection?.Cancel(); };
        Loaded += (_, _) =>
        {
            var p = Model.Settings;
            Folder.Text = p.Folder;
            ShotPath.Text = Model.ScreenshotsFolder;
            UiLanguage.SelectedIndex = p.Language == "en" ? 1 : 0;
            Steam.IsChecked = p.Steam;
            UpdateConnection();
            Covers.IsChecked = p.Covers;
            Tray.IsChecked = p.Tray;
            Startup.IsChecked = !App.Demo && Preferences.AutoStart;
            Startup.IsEnabled = Tray.IsEnabled = !App.Demo;
            if (App.Demo) Tray.IsChecked = false;
            Rate.IsChecked = p.Rate;
            Capture.IsChecked = p.Capture;
            _shortcut = p.Shortcut;
            Shortcut.Text = _shortcut.ToString();
        };
    }

    private CancellationTokenSource? _connection;
    private void UpdateConnection()
    {
        Connection.Text = Model.CoversConnected ? T("SteamGridDB подключён", "SteamGridDB connected") : T("Подключите SteamGridDB для поиска обложек", "Connect SteamGridDB to find covers");
        Connection.Foreground = Model.CoversConnected ? System.Windows.Media.Brushes.Aquamarine : System.Windows.Media.Brushes.Lavender;
        AccessForm.Visibility = Model.CoversConnected ? Visibility.Collapsed : Visibility.Visible;
        ReplaceKey.Visibility = Model.CoversConnected ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ShowAccess(object sender, RoutedEventArgs e)
    {
        AccessForm.Visibility = Visibility.Visible;
        ReplaceKey.Visibility = Visibility.Collapsed;
        Access.Focus();
    }

    private void GetKey(object sender, RoutedEventArgs e)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                "https://www.steamgriddb.com/profile/preferences/api") { UseShellExecute = true });
        }
        catch (Exception) { KeyHint.Text = T("Откройте steamgriddb.com/profile/preferences/api в браузере.", "Open steamgriddb.com/profile/preferences/api in a browser."); }
    }

    private async void Connect(object sender, RoutedEventArgs e)
    {
        if (_connection != null) return;
        using var request = new CancellationTokenSource();
        _connection = request;
        ApplyKey.IsEnabled = false;
        KeyHint.Text = T("Проверяем подключение…", "Checking connection…");
        try
        {
            await Model.ConnectCoversAsync(Access.Password, request.Token);
            Access.Clear();
            UpdateConnection();
            KeyHint.Text = "";
        }
        catch (System.Net.Http.HttpRequestException ex) when (ex.StatusCode is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden)
        { KeyHint.Text = T("Сервис отклонил ключ. Скопируйте его ещё раз.", "Key rejected. Copy the full key and try again."); }
        catch (Exception) { KeyHint.Text = T("Не удалось подключиться. Проверьте ключ и соединение.", "Connection failed. Check your key and network."); }
        finally { _connection = null; ApplyKey.IsEnabled = true; }
    }

    private void Browse(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFolderDialog();
        if (picker.ShowDialog() == true) Folder.Text = picker.FolderName;
    }

    private void Save(object sender, RoutedEventArgs e)
    {
        try
        {
            _feedbackTimer.Stop();
            var path = Folder.Text.Trim();
            if (path != Model.Settings.Folder && path.Length > 0 && (!Path.IsPathFullyQualified(path) || !Directory.Exists(path)))
                throw new DirectoryNotFoundException(T("Укажите существующую папку или очистите поле.", "Select an existing folder or clear the path."));
            var window = (MainWindow)Window.GetWindow(this);
            if (!window.EnableCapture(Capture.IsChecked == true, _shortcut))
            {
                window.UpdateCapture();
                throw new InvalidOperationException((Locale.English ? $"{_shortcut} is in use. Choose another shortcut." : $"Клавиша {_shortcut} уже занята. Выберите другую."));
            }
            window.EnableCapture(false);
            if (!App.Demo && Preferences.AutoStart != Startup.IsChecked) Preferences.AutoStart = Startup.IsChecked == true;
            var p = Model.Settings;
            p.Tray = Tray.IsChecked == true;
            p.Rate = Rate.IsChecked == true;
            p.Capture = Capture.IsChecked == true;
            p.Shortcut = _shortcut;
            window.UpdateCapture();
            p.Folder = path;
            p.Steam = Steam.IsChecked == true;
            p.Covers = Covers.IsChecked == true;
            p.ScreenshotPath = ShotPath.Text;
            var before = p.Language;
            p.Language = UiLanguage.SelectedIndex == 1 ? "en" : "ru";
            p.Save(Model.DataFolder);
            if (before != p.Language) Model.ApplyLanguage();
            UpdateConnection();
            Model.ScanCommand.Execute(null);
            Feedback.Text = T("Настройки сохранены", "Settings saved");
            _feedbackTimer.Start();
        }
        catch (Exception ex) { Feedback.Text = ex.Message; }
    }

    private void Guide(object sender, RoutedEventArgs e)
    {
        if (new Welcome(Window.GetWindow(this), Model).ShowDialog() != true) return;
        Folder.Text = Model.Settings.Folder;
        Steam.IsChecked = Model.Settings.Steam;
        Capture.IsChecked = Model.Settings.Capture;
        ((MainWindow)Window.GetWindow(this)).UpdateCapture();
        Model.ScanCommand.Execute(null);
    }

    private void ExitApp(object sender, RoutedEventArgs e) => ((MainWindow)Window.GetWindow(this)).ExitApp();
}
