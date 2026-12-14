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
    private void BeginRecording(object sender, KeyboardFocusChangedEventArgs e)
    {
        ((MainWindow)Window.GetWindow(this)).BeginShortcutEdit();
        Shortcut.Text = "Нажмите клавиши…";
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

    private void ResetShortcut(object sender, RoutedEventArgs e)
    {
        _shortcut = CaptureShortcut.Default;
        Shortcut.Text = _shortcut.ToString();
    }

    private MainViewModel Model => (MainViewModel)DataContext;
    public SettingsView()
    {
        InitializeComponent();
        Unloaded += (_, _) => _connection?.Cancel();
        Loaded += (_, _) =>
        {
            var p = Model.Settings;
            Folder.Text = p.Folder;
            Steam.IsChecked = p.Steam;
            UpdateConnection();
            Covers.IsChecked = p.Covers;
            Tray.IsChecked = p.Tray;
            Startup.IsChecked = Preferences.AutoStart;
            Rate.IsChecked = p.Rate;
            Capture.IsChecked = p.Capture;
            _shortcut = p.Shortcut;
            Shortcut.Text = _shortcut.ToString();
        };
    }

    private CancellationTokenSource? _connection;
    private void UpdateConnection()
    {
        Connection.Text = Model.CoversConnected ? "SteamGridDB подключён" : "Подключите SteamGridDB для поиска обложек";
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
        catch (Exception) { KeyHint.Text = "Откройте steamgriddb.com/profile/preferences/api в браузере."; }
    }

    private async void Connect(object sender, RoutedEventArgs e)
    {
        if (_connection != null) return;
        using var request = new CancellationTokenSource();
        _connection = request;
        ApplyKey.IsEnabled = false;
        KeyHint.Text = "Проверяем подключение…";
        try
        {
            await Model.ConnectCoversAsync(Access.Password, request.Token);
            Access.Clear();
            UpdateConnection();
            KeyHint.Text = "";
        }
        catch (System.Net.Http.HttpRequestException ex) when (ex.StatusCode is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden)
        { KeyHint.Text = "Сервис отклонил ключ. Скопируйте его ещё раз."; }
        catch (Exception) { KeyHint.Text = "Не удалось подключиться. Проверьте ключ и соединение."; }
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
            var path = Folder.Text.Trim();
            if (path != Model.Settings.Folder && path.Length > 0 && (!Path.IsPathFullyQualified(path) || !Directory.Exists(path)))
                throw new DirectoryNotFoundException("Укажите существующую папку или очистите поле.");
            var window = (MainWindow)Window.GetWindow(this);
            if (!window.EnableCapture(Capture.IsChecked == true, _shortcut))
            {
                window.UpdateCapture();
                throw new InvalidOperationException($"Клавиша {_shortcut} уже занята. Выберите другую.");
            }
            window.EnableCapture(false);
            if (Preferences.AutoStart != Startup.IsChecked) Preferences.AutoStart = Startup.IsChecked == true;
            var p = Model.Settings;
            p.Tray = Tray.IsChecked == true;
            p.Rate = Rate.IsChecked == true;
            p.Capture = Capture.IsChecked == true;
            p.Shortcut = _shortcut;
            window.UpdateCapture();
            p.Folder = path;
            p.Steam = Steam.IsChecked == true;
            p.Covers = Covers.IsChecked == true;
            p.Save(Model.DataFolder);
            Model.ScanCommand.Execute(null);
            Feedback.Text = "Настройки сохранены";
        }
        catch (Exception ex) { Feedback.Text = ex.Message; }
    }

    private void ExitApp(object sender, RoutedEventArgs e) => ((MainWindow)Window.GetWindow(this)).ExitApp();
}
