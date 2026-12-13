using GamerHub.UI.Services;
using GamerHub.UI.ViewModels;
using Microsoft.Win32;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace GamerHub.UI.Views.Settings;

public partial class SettingsView : UserControl
{
    private MainViewModel Model => (MainViewModel)DataContext;
    public SettingsView()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            var p = Model.Settings;
            Folder.Text = p.Folder;
            Steam.IsChecked = p.Steam;
            Covers.IsChecked = p.Covers;
            Tray.IsChecked = p.Tray;
            Startup.IsChecked = Preferences.AutoStart;
            Rate.IsChecked = p.Rate;
            Capture.IsChecked = p.Capture;
        };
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
            if (!window.EnableCapture(Capture.IsChecked == true))
                throw new InvalidOperationException("Сочетание Ctrl + Alt + F10 уже занято.");
            if (Preferences.AutoStart != Startup.IsChecked) Preferences.AutoStart = Startup.IsChecked == true;
            var p = Model.Settings;
            p.Tray = Tray.IsChecked == true;
            p.Rate = Rate.IsChecked == true;
            p.Capture = Capture.IsChecked == true;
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
