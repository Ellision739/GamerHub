using GamerHub.UI.ViewModels;
using System.Collections;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace GamerHub.UI.Views;

// A viewport-sized pool keeps templates alive when scrolling or opening another album.
public partial class TileList : UserControl
{
    // A new sort should start at the best match even when the item count stays the same.
    public static readonly DependencyProperty OrderKeyProperty = DependencyProperty.Register(
        nameof(OrderKey), typeof(object), typeof(TileList), new PropertyMetadata(null,
            (sender, _) => ((TileList)sender).Scroller.ScrollToTop()));
    public object? OrderKey { get => GetValue(OrderKeyProperty); set => SetValue(OrderKeyProperty, value); }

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

    private readonly List<ContentPresenter> _slots = [];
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
        bool removed = list.IsLibraryRemoval(items);
        if (!removed && items.Length != list._items.Length) list.Scroller.ScrollToTop();
        list._items = items;
        list.Empty.Visibility = list._items.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        list.UpdateViewport(true);
        if (removed && list.IsLoaded)
        {
            list._pending?.Abort();
            list._pending = null;
            list.Realize(reuseCards: true);
        }
    }

    private bool IsLibraryRemoval(object[] next)
    {
        if (_items.Length != next.Length + 1 || DataContext is not MainViewModel model) return false;
        int i = 0;
        while (i < next.Length && ReferenceEquals(_items[i], next[i])) i++;
        return _items[i] is GameCard card && !model.ContainsGame(card);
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
        while (_slots.Count > capacity)
        {
            Surface.Children.Remove(_slots[^1]);
            _slots.RemoveAt(_slots.Count - 1);
        }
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
            _pending = Dispatcher.InvokeAsync(() => Realize(), priority);
    }

    private void Realize(bool reuseCards = false)
    {
        if (!IsLoaded) return;
        // Move only rows crossing the viewport edge. Yield between batches to service input.
        int budget = 6;
        while (_next < _capacity && budget > 0)
        {
            int index = _first + _next++;
            int slot = index % _capacity;
            if (slot >= _slots.Count)
            {
                if (index >= _items.Length && !PrepareEmptySlots) continue;
                while (_slots.Count <= slot)
                {
                    var presenter = new ContentPresenter { ContentTemplate = TileTemplate };
                    _slots.Add(presenter);
                    Surface.Children.Add(presenter);
                }
                budget -= 2;
            }
            var item = index < _items.Length ? _items[index] : null;
            // Shift the visible presenters with their games, keeping decoded covers attached.
            if (reuseCards && item != null && !ReferenceEquals(_slots[slot].Content, item))
            {
                int old = _slots.FindIndex(p => ReferenceEquals(p.Content, item));
                if (old >= 0) (_slots[slot], _slots[old]) = (_slots[old], _slots[slot]);
            }
            var tile = _slots[slot];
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
