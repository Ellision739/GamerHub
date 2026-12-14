using GamerHub.UI.ViewModels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Data;
using System.Globalization;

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
    private Point _origin;
    public TiersView() => InitializeComponent();
    private void BeginDrag(object sender, MouseButtonEventArgs e) => _origin = e.GetPosition(this);
    private void DragCard(object sender, MouseEventArgs e)
    {
        if (sender is not Button { IsPressed: true, DataContext: GameCard card } button || e.LeftButton != MouseButtonState.Pressed) return;
        var offset = e.GetPosition(this) - _origin;
        if (Math.Abs(offset.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(offset.Y) < SystemParameters.MinimumVerticalDragDistance) return;
        button.ReleaseMouseCapture();
        DragDrop.DoDragDrop(button, new DataObject(typeof(GameCard), card), DragDropEffects.Move);
    }
    private void DropCard(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(typeof(GameCard)) is not GameCard game || sender is not FrameworkElement { Tag: string label }) return;
        var model = (MainViewModel)DataContext;
        model.Picked = game;
        model.AssignCommand.Execute(label);
        e.Handled = true;
    }
}
