using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace GamerHub.UI.Views;

// A click latches auto-scroll. A press followed by a drag scrolls until release.
internal sealed class MiddleScroll
{
    private readonly Window _window;
    private ScrollViewer? _viewer;
    private Point _origin;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private readonly Popup _anchor = new()
    {
        Placement = PlacementMode.Relative, AllowsTransparency = true, IsHitTestVisible = false,
        Child = new Border
        {
            Width = 34, Height = 34, Background = new SolidColorBrush(Color.FromRgb(64, 46, 99)),
            BorderBrush = Brushes.Plum, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(17),
            Child = new TextBlock { Text = "↕", Foreground = Brushes.White, FontSize = 21,
                VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center }
        }
    };

    internal MiddleScroll(Window window)
    {
        _window = window;
        _anchor.PlacementTarget = window;
        window.PreviewMouseDown += Begin;
        window.PreviewMouseUp += (_, e) =>
        {
            if (_viewer == null || e.ChangedButton != MouseButton.Middle) return;
            if ((e.GetPosition(window) - _origin).Length > 8) Stop();
            e.Handled = true;
        };
        window.PreviewKeyDown += (_, e) =>
        {
            if (_viewer == null) return;
            Stop();
            e.Handled = e.Key == Key.Escape;
        };
        window.PreviewMouseWheel += (_, _) => Stop();
        window.Deactivated += (_, _) => Stop();
        window.LostMouseCapture += (_, _) => { if (Mouse.Captured != window) Stop(); };
        _timer.Tick += (_, _) => Scroll();
    }

    private void Begin(object sender, MouseButtonEventArgs e)
    {
        if (_viewer != null) { Stop(); e.Handled = true; return; }
        if (e.ChangedButton != MouseButton.Middle || Mouse.Captured != null) return;
        for (var node = _window.InputHitTest(e.GetPosition(_window)) as DependencyObject; node != null;
             node = node is Visual ? VisualTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node))
        {
            if (node is not ScrollViewer { ScrollableHeight: > 0 } viewer) continue;
            if (!_window.CaptureMouse()) return;
            _viewer = viewer;
            _origin = e.GetPosition(_window);
            _anchor.HorizontalOffset = _origin.X - 17;
            _anchor.VerticalOffset = _origin.Y - 17;
            _anchor.IsOpen = true;
            Mouse.OverrideCursor = Cursors.ScrollNS;
            _timer.Start();
            e.Handled = true;
            return;
        }
    }

    private void Scroll()
    {
        if (_viewer is not { IsVisible: true } viewer) { Stop(); return; }
        var delta = Mouse.GetPosition(_window).Y - _origin.Y;
        var distance = Math.Max(0, Math.Abs(delta) - 8);
        if (distance == 0) return;
        var speed = Math.Clamp(distance * .07 + distance * distance / 1400, 1, 150);
        viewer.ScrollToVerticalOffset(viewer.VerticalOffset + Math.Sign(delta) * speed);
    }

    private void Stop()
    {
        if (_viewer == null) return;
        _viewer = null;
        _timer.Stop();
        _anchor.IsOpen = false;
        Mouse.OverrideCursor = null;
        if (Mouse.Captured == _window) _window.ReleaseMouseCapture();
    }
}
