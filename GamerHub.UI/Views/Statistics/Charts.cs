using GamerHub.UI.ViewModels;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace GamerHub.UI.Views.Statistics;

public abstract class TimeChart : FrameworkElement
{
    public static readonly DependencyProperty ItemsProperty = DependencyProperty.Register(nameof(Items),
        typeof(ChartItem[]), typeof(TimeChart), new FrameworkPropertyMetadata(Array.Empty<ChartItem>(), FrameworkPropertyMetadataOptions.AffectsRender));

    public ChartItem[] Items
    {
        get => (ChartItem[])GetValue(ItemsProperty);
        set => SetValue(ItemsProperty, value);
    }

    protected static SolidColorBrush Paint(string hex) => new((Color)ColorConverter.ConvertFromString(hex));
}

public sealed class GenreRing : TimeChart
{
    protected override void OnRender(DrawingContext dc)
    {
        var center = new Point(ActualWidth / 2, ActualHeight / 2);
        var radius = Math.Min(ActualWidth, ActualHeight) * .39;
        var width = radius * .44;
        if (radius <= 0) return;
        var total = Items.Sum(i => i.Seconds);
        if (total == 0 || Items.Length == 1)
        {
            dc.DrawEllipse(null, new Pen(Paint(total == 0 ? "#2D3345" : Items[0].Color), width), center, radius, radius);
            return;
        }
        Point At(double a) => new(center.X + radius * Math.Cos(a), center.Y + radius * Math.Sin(a));
        double start = -Math.PI / 2;
        foreach (var item in Items)
        {
            double sweep = Math.Tau * item.Seconds / total;
            double end = start + sweep - Math.Min(.036, sweep / 5);
            var arc = new StreamGeometry();
            using (var ctx = arc.Open())
            {
                ctx.BeginFigure(At(start), false, false);
                ctx.ArcTo(At(end), new Size(radius, radius), 0, end - start > Math.PI, SweepDirection.Clockwise, true, true);
            }
            dc.DrawGeometry(null, new Pen(Paint(item.Color), width), arc);
            start += sweep;
        }
    }
}

public sealed class WeeklyChart : TimeChart
{
    protected override void OnRender(DrawingContext dc)
    {
        if (Items is not { Length: > 1 } || ActualWidth < 150 || ActualHeight < 60) return;
        var ink = Paint("#A6B2CA");
        var teal = Paint("#24E0C3");
        var rule = new Pen(Paint("#303649"), 1);
        var font = new Typeface("Segoe UI");
        void Label(string value, double x, double y, Brush color)
        {
            var text = new FormattedText(value, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                font, 12, color, VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(text, new Point(Math.Clamp(x - text.Width / 2, 0, ActualWidth - text.Width), y));
        }
        var max = Items.Max(i => i.Seconds);
        var unit = max == 0 ? 3600 : max < 60 ? 1 : max < 3600 ? 60 : 3600;
        var suffix = unit == 1 ? T(" с", " s") : unit == 60 ? T(" м", " m") : T(" ч", " h");
        var interval = Math.Max(1, Math.Ceiling(max / (4d * unit)));
        double bottom = ActualHeight - 28, height = bottom - 25;
        double step = (ActualWidth - 90) / (Items.Length - 1);
        for (int j = 0; j <= 4; j++)
        {
            var y = bottom - j * height / 4;
            dc.DrawLine(rule, new Point(56, y), new Point(ActualWidth - 34, y));
            Label($"{interval * j}{suffix}", 19, y - 9, ink);
        }
        var points = Items.Select((item, i) => new Point(56 + i * step, bottom - height * item.Seconds / (4 * interval * unit))).ToArray();
        var curve = new StreamGeometry();
        using (var ctx = curve.Open())
        {
            ctx.BeginFigure(points[0], true, false);
            for (int i = 1; i < points.Length; i++)
            {
                var mid = points[i].X - step / 2;
                ctx.BezierTo(new Point(mid, points[i - 1].Y), new Point(mid, points[i].Y), points[i], true, true);
            }
            ctx.LineTo(new Point(points[^1].X, bottom), false, false);
            ctx.LineTo(new Point(points[0].X, bottom), false, false);
        }
        dc.DrawGeometry(new LinearGradientBrush(Color.FromArgb(86, 21, 233, 202), Color.FromArgb(0, 21, 233, 202), 90),
            new Pen(teal, 2.5), curve);
        for (int i = 0; i < points.Length; i++)
        {
            var p = points[i];
            dc.DrawEllipse(Paint("#192332"), new Pen(teal, 2), p, 4, 4);
            Label(step < 96 ? Items[i].Label[..5] : Items[i].Label, p.X, bottom + 9, ink);
            if (Items[i].Seconds > 0)
            {
                var value = step >= 105 ? Items[i].Time : TimeSpan.FromSeconds(Items[i].Seconds) switch
                {
                    { TotalHours: >= 1 } span => $"{(int)span.TotalHours}:{span.Minutes:00}",
                    { TotalMinutes: >= 1 } span => (Locale.English ? $"{span.Minutes} m" : $"{span.Minutes} м"),
                    var span => (Locale.English ? $"{span.Seconds} s" : $"{span.Seconds} с")
                };
                Label(value, i == 0 ? Math.Max(78, p.X) : p.X, p.Y - 23, teal);
            }
        }
    }
}
