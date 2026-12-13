using GamerHub.UI.ViewModels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace GamerHub.UI.Views.Tiers;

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
