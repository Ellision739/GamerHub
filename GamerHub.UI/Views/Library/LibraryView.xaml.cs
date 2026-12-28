using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace GamerHub.UI.Views.Library;

public partial class LibraryView : UserControl
{
    public LibraryView()
    {
        InitializeComponent();
        SizeChanged += (_, e) => RandomLabel.Visibility = e.NewSize.Width < 850 ? Visibility.Collapsed : Visibility.Visible;
        IsVisibleChanged += (_, _) => { if (!IsVisible) AddMenu.IsOpen = false; };
    }

    private void OpenAddMenu(object sender, RoutedEventArgs e) => AddMenu.IsOpen = true;
    private void FocusAddMenu(object sender, EventArgs e) => InstalledGame.Focus();
    private void CloseAddMenu(object sender, RoutedEventArgs e) => AddMenu.IsOpen = false;

    private void AddMenuKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            AddMenu.IsOpen = false;
            AddButton.Focus();
        }
        else if (e.Key is Key.Up or Key.Down && Keyboard.FocusedElement is UIElement current)
            current.MoveFocus(new TraversalRequest(e.Key == Key.Down ? FocusNavigationDirection.Next : FocusNavigationDirection.Previous));
        else return;
        e.Handled = true;
    }
}
