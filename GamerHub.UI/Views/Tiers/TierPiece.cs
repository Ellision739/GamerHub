using GamerHub.UI.Services;
using GamerHub.UI.ViewModels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace GamerHub.UI.Views.Tiers;

// One lightweight drawing per button. The same decoded thumbnail fills the backdrop and the foreground.
public sealed class TierPiece : Button
{
    public static readonly DependencyProperty BoardProperty = DependencyProperty.Register(nameof(Board),
        typeof(TierList), typeof(TierPiece), new FrameworkPropertyMetadata(null,
            FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.AffectsMeasure));
    public static readonly DependencyProperty PickedProperty = DependencyProperty.Register(nameof(Picked),
        typeof(GameCard), typeof(TierPiece), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    public TierList? Board { get => (TierList?)GetValue(BoardProperty); set => SetValue(BoardProperty, value); }
    public GameCard? Picked { get => (GameCard?)GetValue(PickedProperty); set => SetValue(PickedProperty, value); }
    private static readonly Typeface Face = new("Segoe UI");
    private static readonly Brush Caption = new SolidColorBrush(Color.FromArgb(220, 18, 14, 27));
    private static readonly Pen Highlight = new(Brushes.Turquoise, 3);
    private ImageSource? _image;

    public TierPiece()
    {
        DataContextChanged += (_, e) =>
        {
            var card = e.NewValue as GameCard;
            ToolTip = card?.Title;
            System.Windows.Automation.AutomationProperties.SetName(this, card?.Title ?? "");
            PreviewImage.SetPath(this, card?.BoardTile == null ? card?.Cover : null);
            InvalidateVisual();
        };
    }

    internal void SetThumbnail(ImageSource? image)
    {
        _image = image;
        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size constraint) => new(76, Board?.CardHeight ?? 114);

    protected override void OnRender(DrawingContext dc)
    {
        if (DataContext is not GameCard game || ActualWidth < 10 || ActualHeight < 10) return;
        var bounds = new Rect(RenderSize);
        dc.PushClip(new RectangleGeometry(bounds, 5, 5));
        dc.DrawRectangle(Background, null, bounds);
        if ((game.BoardTile ?? _image) is { Width: > 0, Height: > 0 } source)
        {
            var x = ActualWidth / source.Width;
            var y = ActualHeight / source.Height;
            void Draw(double scale)
            {
                var w = source.Width * scale;
                var h = source.Height * scale;
                dc.DrawImage(source, new Rect((ActualWidth - w) / 2, (ActualHeight - h) / 2, w, h));
            }
            if (Math.Abs(x - y) > .01)
            {
                dc.PushOpacity(.45);
                Draw(Math.Max(x, y));
                dc.Pop();
            }
            Draw(Math.Min(x, y));
        }
        else dc.DrawText(Label(game.Initials, 18), new Point(4, ActualHeight / 2 - 15));
        if (Board?.ShowTitles == true)
        {
            dc.DrawRectangle(Caption, null, new Rect(0, ActualHeight - 20, ActualWidth, 20));
            dc.DrawText(Label(game.Title, 10), new Point(4, ActualHeight - 17));
        }
        if (Picked?.Id == game.Id)
            dc.DrawRoundedRectangle(null, Highlight, new Rect(1.5, 1.5, ActualWidth - 3, ActualHeight - 3), 5, 5);
        dc.Pop();
    }

    private FormattedText Label(string text, double size) => new(text, Locale.Culture,
        FlowDirection.LeftToRight, Face, size, Brushes.White, VisualTreeHelper.GetDpi(this).PixelsPerDip)
    {
        MaxTextWidth = ActualWidth - 8, MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis
    };
}
