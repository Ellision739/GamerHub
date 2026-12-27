using GamerHub.UI.ViewModels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace GamerHub.UI.Views;

// Create a popup only for the card that was clicked. A recycled tile can change owners.
public sealed class GameMenuButton : Button
{
    public bool StatusOnly { get; set; }
    protected override void OnClick()
    {
        base.OnClick();
        if (DataContext is not GameCard game) return;
        var menu = new GameMenu { PlacementTarget = this, DataContext = game };
        if (StatusOnly) menu.ShowStatusChoices();
        DataContextChanged += CloseMenu;
        IsVisibleChanged += CloseMenu;
        menu.Closed += (_, _) =>
        {
            DataContextChanged -= CloseMenu;
            IsVisibleChanged -= CloseMenu;
        };
        menu.IsOpen = true;

        void CloseMenu(object sender, DependencyPropertyChangedEventArgs args) => menu.IsOpen = false;
    }
}

public partial class GameMenu : Popup
{
    public GameMenu()
    {
        InitializeComponent();
        Opened += (_, _) => Child.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        Child.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                IsOpen = false;
                PlacementTarget?.Focus();
            }
            else if (e.Key is Key.Up or Key.Down && Keyboard.FocusedElement is UIElement current)
                current.MoveFocus(new TraversalRequest(e.Key == Key.Up ? FocusNavigationDirection.Previous : FocusNavigationDirection.Next));
            else return;
            e.Handled = true;
        };
    }

    private void Back(object sender, RoutedEventArgs e)
    {
        MenuPanel.Visibility = Visibility.Visible;
        StatusPanel.Visibility = Visibility.Collapsed;
        MenuPanel.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
    }
    private void Statuses(object sender, RoutedEventArgs e) => ShowStatusChoices(allowBack: true);

    internal void ShowStatusChoices(bool allowBack = false)
    {
        BackButton.Visibility = allowBack ? Visibility.Visible : Visibility.Collapsed;
        if (DataContext is GameCard card)
            StatusList.ItemsSource = GameCard.Statuses.Select((name, i) =>
                new { Name = name, Accent = GameCard.StatusPalette[i], Active = card.Status == name });
        MenuPanel.Visibility = Visibility.Collapsed;
        StatusPanel.Visibility = Visibility.Visible;
        if (IsOpen) StatusPanel.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
    }
    private void Invoke(Action<MainViewModel,GameCard> action)
    {
        IsOpen = false;
        if (Window.GetWindow(PlacementTarget)?.DataContext is MainViewModel model && DataContext is GameCard card) action(model,card);
    }
    private void ChangeStatus(object sender, RoutedEventArgs e) => Invoke((model,card) =>
        model.ChangeStatus(card, (string)((Button)sender).Tag));
    private void Cover(object sender, RoutedEventArgs e) => Invoke((m,c) => m.ChooseCoverCommand.Execute(c));
    private void Install(object sender, RoutedEventArgs e) => Invoke((m,c) => m.ToggleInstallationCommand.Execute(c));
    private void Edit(object sender, RoutedEventArgs e) => Invoke((m,c) => m.EditCommand.Execute(c));
    private void DeleteGame(object sender, RoutedEventArgs e) => Invoke((m,c) => m.DeleteGameCommand.Execute(c));
    private void HideGame(object sender, RoutedEventArgs e) => Invoke((m,c) => m.HideCommand.Execute(c));
}
