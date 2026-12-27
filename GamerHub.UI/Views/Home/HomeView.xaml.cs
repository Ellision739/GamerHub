using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;

namespace GamerHub.UI.Views.Home;

public partial class HomeView : UserControl
{
    private string? _category;
    private ScrollViewer? Row => Shelf.Template?.FindName("RowScroll", Shelf) as ScrollViewer;

    public HomeView() => InitializeComponent();

    private void ShelfChanged(object sender, DataTransferEventArgs e)
    {
        var category = ((TextBlock)sender).Text;
        if (_category == category) return;
        _category = category;
        if (Shelf?.IsLoaded == true) Row?.ScrollToLeftEnd();
    }

    private void TrackShelf(object sender, ScrollChangedEventArgs e)
    {
        if (sender is not ScrollViewer row || e.OriginalSource != row) return;
        bool overflow = row.ScrollableWidth > 1 && row.ViewportWidth > 0 && Shelf.Items.Count > 0;
        ShelfTools.Visibility = overflow ? Visibility.Visible : Visibility.Collapsed;
        if (!overflow) return;
        double width = row.ExtentWidth / Shelf.Items.Count;
        int first = (int)Math.Ceiling((row.HorizontalOffset - .5) / width) + 1;
        int last = (int)Math.Floor((row.HorizontalOffset + row.ViewportWidth + .5) / width);
        ShelfRange.Text = $"{first}–{last}   /   {Shelf.Items.Count}";
        Earlier.IsEnabled = row.HorizontalOffset > .5;
        Later.IsEnabled = row.HorizontalOffset < row.ScrollableWidth - .5;
    }

    private void PageShelf(object sender, RoutedEventArgs e)
    {
        if (Row is not { } row || Shelf.Items.Count == 0 || row.ExtentWidth <= 0) return;
        double width = row.ExtentWidth / Shelf.Items.Count;
        double page = Math.Max(1, Math.Floor(row.ViewportWidth / width));
        double index = row.HorizontalOffset / width;
        double next = sender == Later ? Math.Floor(index) + page : Math.Ceiling(index) - page;
        row.ScrollToHorizontalOffset(Math.Clamp(next * width, 0, row.ScrollableWidth));
    }

    private void BrowseShelf(object sender, MouseWheelEventArgs e)
    {
        if (sender is not ScrollViewer row) return;
        if (Keyboard.Modifiers == ModifierKeys.Shift && row.ScrollableWidth > 0)
            row.ScrollToHorizontalOffset(row.HorizontalOffset - Math.Sign(e.Delta) * row.ExtentWidth / Math.Max(1, Shelf.Items.Count));
        else
            RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = MouseWheelEvent });
        e.Handled = true;
    }
}
