using System.Collections;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace GamerHub.UI.Views;

// A viewport-sized pool keeps templates alive when scrolling or opening another album.
public partial class TileList : UserControl
{
    public static readonly DependencyProperty SourceProperty = DependencyProperty.Register(
        nameof(Source), typeof(IEnumerable), typeof(TileList), new PropertyMetadata(null, OnSourceChanged));
    public static readonly DependencyProperty TileTemplateProperty = DependencyProperty.Register(
        nameof(TileTemplate), typeof(DataTemplate), typeof(TileList));

    public IEnumerable? Source { get => (IEnumerable?)GetValue(SourceProperty); set => SetValue(SourceProperty, value); }
    public DataTemplate TileTemplate { get => (DataTemplate)GetValue(TileTemplateProperty); set => SetValue(TileTemplateProperty, value); }
    public double TileWidth { get; set; } = 184;
    public double RowHeight { get; set; } = 316;
    public static readonly DependencyProperty ScaleProperty = DependencyProperty.Register(
        nameof(Scale), typeof(int), typeof(TileList), new PropertyMetadata(100, (sender, _) =>
        {
            var list = (TileList)sender;
            var anchor = list._first;
            list.Surface.LayoutTransform = new System.Windows.Media.ScaleTransform(list.Zoom, list.Zoom);
            list.UpdateViewport(true);
            if (list.IsLoaded) list.Scroller.ScrollToVerticalOffset(anchor / list.Columns * list.RowHeight * list.Zoom);
        }));
    public int Scale { get => (int)GetValue(ScaleProperty); set => SetValue(ScaleProperty, value); }
    private double Zoom => Math.Clamp(Scale, 75, 150) / 100d;
    public bool PrepareEmptySlots { get; set; }
    public int Columns { get; private set; } = 1;

    private object[] _items = [];
    private DispatcherOperation? _pending;
    private int _first;
    private int _capacity;
    private double _width;
    private int _next;

    public TileList()
    {
        InitializeComponent();
        Loaded += (_, _) => UpdateViewport(true);
        Scroller.SizeChanged += (_, _) => UpdateViewport();
        Scroller.ScrollChanged += (_, e) =>
        {
            if (e.OriginalSource == Scroller) UpdateViewport();
        };
        IsVisibleChanged += (_, _) => QueueTiles();
    }

    private static void OnSourceChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        var list = (TileList)sender;
        var items = list.Source?.Cast<object>().ToArray() ?? [];
        if (items.Length != list._items.Length) list.Scroller.ScrollToTop();
        list._items = items;
        list.Empty.Visibility = list._items.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        list.UpdateViewport(true);
    }

    private void UpdateViewport(bool changed = false)
    {
        if (!IsLoaded || Scroller.ActualWidth <= 0 || Scroller.ActualHeight <= 0) return;
        var width = Math.Max(1, Scroller.ActualWidth - SystemParameters.VerticalScrollBarWidth) / Zoom;
        var viewport = Scroller.ActualHeight / Zoom;
        var columns = Math.Max(1, (int)(width / TileWidth));
        var height = Math.Ceiling((double)_items.Length / columns) * RowHeight;
        Surface.Height = height;
        var offset = Math.Clamp(Scroller.VerticalOffset / Zoom, 0, Math.Max(0, height - viewport));
        var first = (int)(offset / RowHeight) * columns;
        var capacity = ((int)Math.Ceiling(viewport / RowHeight) + 1) * columns;
        if (!changed && _first == first && _capacity == capacity && Columns == columns && _width == width) return;
        _width = width;
        _first = first;
        _capacity = capacity;
        Columns = columns;
        if (Surface.Children.Count > capacity)
            Surface.Children.RemoveRange(capacity, Surface.Children.Count - capacity);
        if (changed)
        {
            // Don't leave a previous search or album clickable while the new batch is binding.
            foreach (ContentPresenter tile in Surface.Children)
                tile.IsHitTestVisible = false;
        }
        _next = 0;
        QueueTiles();
    }

    private void QueueTiles()
    {
        if (!IsLoaded || _next >= _capacity) return;
        var priority = IsVisible ? DispatcherPriority.Background : DispatcherPriority.ContextIdle;
        if (_pending?.Status == DispatcherOperationStatus.Pending)
            _pending.Priority = priority;
        else
            _pending = Dispatcher.InvokeAsync(Realize, priority);
    }

    private void Realize()
    {
        if (!IsLoaded) return;
        // Move only rows crossing the viewport edge. Yield between batches to service input.
        int budget = 6;
        while (_next < _capacity && budget > 0)
        {
            int index = _first + _next++;
            int slot = index % _capacity;
            if (slot >= Surface.Children.Count)
            {
                if (index >= _items.Length && !PrepareEmptySlots) continue;
                while (Surface.Children.Count <= slot)
                    Surface.Children.Add(new ContentPresenter { ContentTemplate = TileTemplate });
                budget -= 2;
            }
            var tile = (ContentPresenter)Surface.Children[slot];
            var item = index < _items.Length ? _items[index] : null;
            if (!ReferenceEquals(tile.Content, item))
            {
                tile.Content = item;
                budget--;
            }
            tile.Visibility = item != null ? Visibility.Visible : PrepareEmptySlots ? Visibility.Hidden : Visibility.Collapsed;
            tile.IsHitTestVisible = item != null;
            tile.Width = _width / Columns;
            Canvas.SetLeft(tile, index % Columns * tile.Width);
            Canvas.SetTop(tile, index / Columns * RowHeight);
        }
        QueueTiles();
    }
}
