using GamerHub.UI.Services;
using GamerHub.UI.ViewModels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace GamerHub.UI.Views.Tiers;

// Both the board and its unranked pool can be much taller than their scroll viewer.
public sealed class TierStrip : Canvas
{
    private const int Pitch = 84;
    private ScrollViewer? _viewer;
    private GameCard[] _cards = [];
    private readonly Dictionary<int, TierPiece> _live = [];
    private bool _queued;
    private int Columns => Math.Max(1, (int)(ActualWidth / Pitch));
    private int RowHeight => (Board?.CardHeight ?? 114) + 8;
    public int Count => _cards.Length;

    public static readonly DependencyProperty CardsProperty = DependencyProperty.Register(nameof(Cards),
        typeof(IEnumerable<GameCard>), typeof(TierStrip), new FrameworkPropertyMetadata(null,
            FrameworkPropertyMetadataOptions.AffectsMeasure, (d, e) =>
            {
                var strip = (TierStrip)d;
                strip._cards = (e.NewValue as IEnumerable<GameCard>)?.ToArray() ?? [];
                strip.Queue();
            }));
    public static readonly DependencyProperty BoardProperty = DependencyProperty.Register(nameof(Board),
        typeof(TierList), typeof(TierStrip), new FrameworkPropertyMetadata(null,
            FrameworkPropertyMetadataOptions.AffectsMeasure, (d, e) => ((TierStrip)d).Queue()));
    public static readonly DependencyProperty PickedProperty = DependencyProperty.Register(nameof(Picked),
        typeof(GameCard), typeof(TierStrip), new PropertyMetadata(null, (d, e) =>
        {
            foreach (var piece in ((TierStrip)d)._live.Values) piece.Picked = (GameCard?)e.NewValue;
        }));

    public IEnumerable<GameCard>? Cards { get => (IEnumerable<GameCard>?)GetValue(CardsProperty); set => SetValue(CardsProperty, value); }
    public TierList? Board { get => (TierList?)GetValue(BoardProperty); set => SetValue(BoardProperty, value); }
    public GameCard? Picked { get => (GameCard?)GetValue(PickedProperty); set => SetValue(PickedProperty, value); }

    public TierStrip()
    {
        Loaded += (_, _) =>
        {
            for (var node = VisualTreeHelper.GetParent(this); node != null; node = VisualTreeHelper.GetParent(node))
                if (node is ScrollViewer viewer) { _viewer = viewer; break; }
            if (_viewer != null) _viewer.ScrollChanged += Scrolled;
            Queue();
        };
        Unloaded += (_, _) =>
        {
            if (_viewer != null) _viewer.ScrollChanged -= Scrolled;
            _viewer = null;
        };
        SizeChanged += (_, _) => Queue();
        IsVisibleChanged += (_, _) => Queue();
    }

    protected override Size MeasureOverride(Size constraint)
    {
        base.MeasureOverride(constraint);
        var columns = Math.Max(1, (int)(constraint.Width / Pitch));
        return new Size(0, Math.Ceiling((double)Count / columns) * RowHeight);
    }

    private void Scrolled(object sender, ScrollChangedEventArgs args) => Queue();

    private void Queue()
    {
        if (_queued || !IsLoaded) return;
        _queued = true;
        Dispatcher.InvokeAsync(Refresh, DispatcherPriority.Background);
    }

    private void Refresh()
    {
        _queued = false;
        if (_viewer == null || !IsVisible || ActualWidth <= 0 ||
            Window.GetWindow(this)?.DataContext is not MainViewModel model) return;
        var top = -TranslatePoint(new Point(), _viewer).Y;
        var columns = Columns;
        var first = Math.Max(0, (int)Math.Floor(top / RowHeight)) * columns;
        var end = Math.Min(Count, (int)Math.Ceiling((top + _viewer.ActualHeight) / RowHeight) * columns);
        foreach (var (index, piece) in _live.ToArray())
        {
            // Keep the drag origin alive while scrolling past it.
            if (piece.IsMouseCaptured || (index >= first && index < end)) continue;
            PreviewImage.SetPath(piece, null);
            Children.Remove(piece);
            _live.Remove(index);
        }
        for (int i = first; i < end; i++)
        {
            if (!_live.TryGetValue(i, out var piece))
            {
                piece = new TierPiece { Template = null, Command = model.PickCommand, Cursor = System.Windows.Input.Cursors.Hand,
                    Background = Brushes.DarkSlateBlue };
                _live.Add(i, piece);
                Children.Add(piece);
                piece.LostMouseCapture += (_, _) => Queue();
            }
            piece.Board = Board;
            piece.Picked = Picked;
            piece.CommandParameter = piece.DataContext = _cards[i];
            SetLeft(piece, i % columns * Pitch + 4);
            SetTop(piece, i / columns * RowHeight + 4);
        }
    }

    public (int Slot, Point Marker) Insertion(Point point)
    {
        var row = Math.Clamp((int)(point.Y / RowHeight), 0, Math.Max(0, Count - 1) / Columns);
        var column = Math.Clamp((int)(point.X / Pitch + .5), 0, Math.Min(Columns, Count - row * Columns));
        return (row * Columns + column, new Point(column * Pitch, row * RowHeight));
    }
}
