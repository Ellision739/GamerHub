using GamerHub.UI.ViewModels;
using System.Windows;
using System.Windows.Controls;

namespace GamerHub.UI.Views;

public partial class GameMenu : UserControl
{
    public GameMenu() => InitializeComponent();
    private void Toggle(object sender, RoutedEventArgs e)
    {
        Back(sender, e);
        Actions.IsOpen = !Actions.IsOpen;
    }
    private void Back(object sender, RoutedEventArgs e)
    {
        MenuPanel.Visibility = Visibility.Visible;
        StatusPanel.Visibility = Visibility.Collapsed;
    }
    private void Statuses(object sender, RoutedEventArgs e)
    {
        MenuPanel.Visibility = Visibility.Collapsed;
        StatusPanel.Visibility = Visibility.Visible;
    }
    private void Invoke(Action<MainViewModel,GameCard> action)
    {
        Actions.IsOpen = false;
        if (Window.GetWindow(this)?.DataContext is MainViewModel model && DataContext is GameCard card) action(model,card);
    }
    private void ChangeStatus(object sender, RoutedEventArgs e) => Invoke((model,card) =>
        model.ChangeStatus(card, (string)((Button)sender).Content));
    private void Cover(object sender, RoutedEventArgs e) => Invoke((m,c) => m.ChooseCoverCommand.Execute(c));
    private void Install(object sender, RoutedEventArgs e) => Invoke((m,c) => m.ToggleInstallationCommand.Execute(c));
    private void Edit(object sender, RoutedEventArgs e) => Invoke((m,c) => m.EditCommand.Execute(c));
    private void HideGame(object sender, RoutedEventArgs e) => Invoke((m,c) => m.HideCommand.Execute(c));
}
