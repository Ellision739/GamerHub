using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace GamerHub.UI.Views;

public partial class PhotoViewer
{
    private const double MaxZoom = 8;
    private const double Factor = 1.25;
    private double _zoom = 1;
    private Vector _pan;
    private Point _dragStart;

    private Point Center => new(Viewport.ActualWidth / 2, Viewport.ActualHeight / 2);

    private void ZoomWheel(object sender, MouseWheelEventArgs e)
    {
        ZoomTo(_zoom * Math.Pow(Factor, e.Delta / 120d), e.GetPosition(Viewport));
        e.Handled = true;
    }

    private void ZoomIn(object sender, RoutedEventArgs e) => ZoomTo(_zoom * Factor, Center);
    private void ZoomOut(object sender, RoutedEventArgs e) => ZoomTo(_zoom / Factor, Center);
    private void Fit(object sender, RoutedEventArgs e) => ResetView();

    private void ResetView()
    {
        if (Viewport.IsMouseCaptured) Viewport.ReleaseMouseCapture();
        _zoom = 1;
        _pan = default;
        ApplyView();
    }

    private void ZoomTo(double scale, Point anchor)
    {
        if (Picture.Source == null) return;
        var next = Math.Clamp(scale, 1, MaxZoom);
        if (next <= 1.00001) { ResetView(); return; }
        // Keep the source pixel under the pointer fixed, except at image edges.
        var offset = anchor - Center;
        _pan = offset + (_pan - offset) * (next / _zoom);
        _zoom = next;
        ApplyView();
    }

    private void StartPan(object sender, MouseButtonEventArgs e)
    {
        if (Picture.Source == null) return;
        _dragStart = e.GetPosition(Viewport);
        if (e.ClickCount == 2) ZoomTo(_zoom > 1 ? 1 : 2, _dragStart);
        else if (_zoom > 1) Viewport.CaptureMouse();
        e.Handled = true;
    }

    private void Pan(object sender, MouseEventArgs e)
    {
        if (!Viewport.IsMouseCaptured) return;
        var point = e.GetPosition(Viewport);
        _pan += point - _dragStart;
        _dragStart = point;
        ApplyView();
    }

    private void EndPan(object sender, MouseButtonEventArgs e) => Viewport.ReleaseMouseCapture();

    private void ResizeViewport(object sender, SizeChangedEventArgs e)
    {
        if (_zoom > 1) ApplyView();
    }

    private void ApplyView()
    {
        double x = Math.Max(0, (Picture.ActualWidth * _zoom - Viewport.ActualWidth) / 2);
        double y = Math.Max(0, (Picture.ActualHeight * _zoom - Viewport.ActualHeight) / 2);
        _pan = new Vector(Math.Clamp(_pan.X, -x, x), Math.Clamp(_pan.Y, -y, y));
        Picture.RenderTransform = new MatrixTransform(_zoom, 0, 0, _zoom, _pan.X, _pan.Y);
        Viewport.Cursor = _zoom > 1 ? Cursors.SizeAll : Cursors.Arrow;
        Minus.IsEnabled = _zoom > 1;
        Plus.IsEnabled = _zoom < MaxZoom;
        ScaleLabel.Content = $"{_zoom:0.##}×";
    }
}
