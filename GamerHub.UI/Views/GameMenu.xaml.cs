using GamerHub.UI.ViewModels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace GamerHub.UI.Views;

// Create a popup only for the card that was clicked. A recycled tile can change owners.
public sealed class GameMenuButton : Button
{
    protected override void OnClick()
    {
        base.OnClick();
        if (DataContext is not GameCard game) return;
        var menu = new GameMenu { PlacementTarget = this, DataContext = game };
        DataContextChanged += CloseMenu;
        menu.Closed += (_, _) => DataContextChanged -= CloseMenu;
        menu.IsOpen = true;

        void CloseMenu(object sender, DependencyPropertyChangedEventArgs args) => menu.IsOpen = false;
    }
}

public partial class GameMenu : Popup
{
    public GameMenu() => InitializeComponent();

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
        IsOpen = false;
        if (Window.GetWindow(PlacementTarget)?.DataContext is MainViewModel model && DataContext is GameCard card) action(model,card);
    }
    private void ChangeStatus(object sender, RoutedEventArgs e) => Invoke((model,card) =>
        model.ChangeStatus(card, (string)((Button)sender).Content));
    private void Cover(object sender, RoutedEventArgs e) => Invoke((m,c) => m.ChooseCoverCommand.Execute(c));
    private void Install(object sender, RoutedEventArgs e) => Invoke((m,c) => m.ToggleInstallationCommand.Execute(c));
    private void Edit(object sender, RoutedEventArgs e) => Invoke((m,c) => m.EditCommand.Execute(c));
    private void DeleteGame(object sender, RoutedEventArgs e) => Invoke((m,c) => m.DeleteGameCommand.Execute(c));
    private void HideGame(object sender, RoutedEventArgs e) => Invoke((m,c) => m.HideCommand.Execute(c));
}
