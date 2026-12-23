using System.Collections;
using System.Windows;
using System.Windows.Controls;

namespace GamerHub.UI.Views;

// Recycle whole rows so a wide collection can wrap without realizing offscreen cards.
public partial class TileList : UserControl
{
    public static readonly DependencyProperty SourceProperty = DependencyProperty.Register(
        nameof(Source), typeof(IEnumerable), typeof(TileList), new PropertyMetadata(null, OnSourceChanged));
    public static readonly DependencyProperty TileTemplateProperty = DependencyProperty.Register(
        nameof(TileTemplate), typeof(DataTemplate), typeof(TileList));
    public static readonly DependencyProperty ColumnsProperty = DependencyProperty.Register(
        nameof(Columns), typeof(int), typeof(TileList), new PropertyMetadata(1));

    public IEnumerable? Source { get => (IEnumerable?)GetValue(SourceProperty); set => SetValue(SourceProperty, value); }
    public DataTemplate TileTemplate { get => (DataTemplate)GetValue(TileTemplateProperty); set => SetValue(TileTemplateProperty, value); }
    public int Columns { get => (int)GetValue(ColumnsProperty); private set => SetValue(ColumnsProperty, value); }
    public double TileWidth { get; set; } = 184;
    public double RowHeight { get; set; } = 310;

    public TileList()
    {
        InitializeComponent();
    }

    protected override Size MeasureOverride(Size constraint)
    {
        if (double.IsFinite(constraint.Width))
        {
            // Reserve scrollbar width even for a short result to prevent layout oscillation.
            var columns = Math.Max(1, (int)((constraint.Width - SystemParameters.VerticalScrollBarWidth) / TileWidth));
            if (Rows.ItemContainerStyle == null)
            {
                // Give virtualization a useful estimate even before nested templates are bound.
                var row = new Style(typeof(ContentPresenter));
                row.Setters.Add(new Setter(MinHeightProperty, RowHeight));
                Rows.ItemContainerStyle = row;
            }
            if (Columns != columns)
            {
                Columns = columns;
                Refresh();
            }
        }
        return base.MeasureOverride(constraint);
    }

    private static void OnSourceChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args) =>
        ((TileList)sender).Refresh();

    private void Refresh() => Rows.ItemsSource = Source?.Cast<object>().Chunk(Columns).ToArray();
}
