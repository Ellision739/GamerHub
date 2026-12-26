using System.Windows;

namespace GamerHub.UI.Resources;

public partial class WindowFrame : ResourceDictionary
{
    public WindowFrame()
    {
        InitializeComponent();
        if (SystemParameters.HighContrast) this["JournalWindow"] = new Style(typeof(Window));
    }

    private void MinimizeWindow(object sender, RoutedEventArgs e) =>
        SystemCommands.MinimizeWindow(Window.GetWindow((DependencyObject)sender));

    private void ToggleWindow(object sender, RoutedEventArgs e)
    {
        var window = Window.GetWindow((DependencyObject)sender);
        if (window.WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(window);
        else SystemCommands.MaximizeWindow(window);
    }

    private void CloseWindow(object sender, RoutedEventArgs e) =>
        SystemCommands.CloseWindow(Window.GetWindow((DependencyObject)sender));
}
