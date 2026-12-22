using GamerHub.UI.ViewModels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Data;
using System.Globalization;
using System.Windows.Media;
using System.Windows.Threading;

namespace GamerHub.UI.Views.Tiers;

public sealed class SelectedPiece : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture) =>
        values[0] is Guid id && values[1] is Guid selected && id == selected ? Visibility.Visible : Visibility.Collapsed;

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public partial class TiersView : UserControl
{
    private readonly DispatcherTimer _scroll = new() { Interval = TimeSpan.FromMilliseconds(20) };
    private Button? _source;
    private ScrollViewer? _viewer;
    private Point _origin;
    private Point _grab;
    private string? _target;
    private int _slot;

    public TiersView()
    {
        InitializeComponent();
        _scroll.Tick += (_, _) => AutoScroll();
        Unloaded += (_, _) => ResetDrag();
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape || _source == null) return;
            ResetDrag();
            e.Handled = true;
        };
    }

    private void BeginDrag(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Button button) return;
        button.Focus();
        if (!button.CaptureMouse()) return;
        _source = button;
        _origin = e.GetPosition(this);
        _grab = e.GetPosition(button);
        e.Handled = true;
    }

    private void DragCard(object sender, MouseEventArgs e)
    {
        if (_source == null || sender != _source) return;
        if (e.LeftButton != MouseButtonState.Pressed) { ResetDrag(); return; }
        var point = e.GetPosition(this);
        if (Overlay.Visibility != Visibility.Visible)
        {
            var offset = point - _origin;
            if (Math.Abs(offset.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(offset.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            Ghost.Height = _source.ActualHeight + 4;
            Marker.Height = Math.Max(12, _source.ActualHeight - 6);
            Ghost.Background = new VisualBrush((Visual)_source.Content);
            Overlay.Visibility = Visibility.Visible;
            _source.Opacity = .32;
            _viewer = ParentOf<ScrollViewer>(this);
            _scroll.Start();
        }
        Position(point);
        e.Handled = true;
    }

    private void AutoScroll()
    {
        if (_viewer == null || _source == null) return;
        var point = Mouse.GetPosition(Pool);
        if (point.X >= 0 && point.X < Pool.ActualWidth && point.Y >= 0 && point.Y < Pool.ActualHeight)
        {
            if (point.Y < 28 || point.Y > Pool.ActualHeight - 28)
            {
                Pool.ScrollToVerticalOffset(Pool.VerticalOffset + (point.Y < 28 ? -12 : 12));
                Position(Mouse.GetPosition(this));
            }
            return;
        }
        var y = Mouse.GetPosition(_viewer).Y;
        var delta = y < 46 ? -14 : y > _viewer.ActualHeight - 46 ? 14 : 0;
        if (delta == 0) return;
        _viewer.ScrollToVerticalOffset(_viewer.VerticalOffset + delta);
        Position(Mouse.GetPosition(this));
    }

    private void Position(Point point)
    {
        Canvas.SetLeft(Ghost, point.X - _grab.X);
        Canvas.SetTop(Ghost, point.Y - _grab.Y);
        _target = null;
        Marker.Visibility = Highlight.Visibility = Visibility.Collapsed;
        var hit = InputHitTest(point) as DependencyObject;
        var row = ParentOf<Border>(hit, b => b.AllowDrop && b.Tag is string);
        if (row?.Tag is not string key) return;
        var items = FindItems(row);
        if (items == null) return;
        _target = key;
        _slot = 0;
        Highlight.Visibility = Visibility.Visible;
        var corner = row.TranslatePoint(new Point(), this);
        Canvas.SetLeft(Highlight, corner.X);
        Canvas.SetTop(Highlight, corner.Y);
        Highlight.Width = row.ActualWidth;
        Highlight.Height = row.ActualHeight;
        if (!items.HasItems) return;

        var marker = new Point();
        for (var i = 0; i < items.Items.Count; i++)
        {
            if (items.ItemContainerGenerator.ContainerFromIndex(i) is not FrameworkElement item) continue;
            var start = item.TranslatePoint(new Point(), this);
            if (i > 0 && point.Y < start.Y && start.Y > marker.Y) break;
            var before = point.Y < start.Y || (point.Y <= start.Y + item.ActualHeight && point.X < start.X + item.ActualWidth / 2);
            marker = new Point(start.X + (before ? 0 : item.ActualWidth), start.Y);
            _slot = before ? i : i + 1;
            if (before) break;
        }
        Marker.Visibility = Visibility.Visible;
        Canvas.SetLeft(Marker, marker.X - 2);
        Canvas.SetTop(Marker, marker.Y + 6);
    }

    private static T? ParentOf<T>(DependencyObject? node, Func<T, bool>? match = null) where T : DependencyObject
    {
        for (; node != null; node = VisualTreeHelper.GetParent(node))
            if (node is T result && (match == null || match(result))) return result;
        return null;
    }

    private static ItemsControl? FindItems(DependencyObject node)
    {
        if (node is ItemsControl items) return items;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
            if (FindItems(VisualTreeHelper.GetChild(node, i)) is { } child) return child;
        return null;
    }

    private void EndDrag(object sender, MouseButtonEventArgs e)
    {
        if (_source == null || sender != _source || _source.DataContext is not GameCard game) return;
        bool dragged = Overlay.Visibility == Visibility.Visible;
        if (dragged) Position(e.GetPosition(this));
        var key = _target;
        ResetDrag();
        e.Handled = true;
        if (DataContext is not MainViewModel model) return;
        if (!dragged) model.PickCommand.Execute(game);
        else if (key != null) model.MoveCard(game, key, _slot);
    }

    private void CancelDrag(object sender, MouseEventArgs e)
    {
        if (_source == sender) ResetDrag();
    }

    private void ResetDrag()
    {
        _scroll.Stop();
        _target = null;
        _viewer = null;
        Ghost.Background = null;
        Overlay.Visibility = Visibility.Collapsed;
        var source = _source;
        _source = null;
        if (source == null) return;
        source.Opacity = 1;
        source.ReleaseMouseCapture();
    }
}
