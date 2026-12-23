using GamerHub.UI.ViewModels;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace GamerHub.UI.Views.Gallery;

public partial class GalleryView : UserControl
{
    public GalleryView() => InitializeComponent();

    private void ArrangeToolbar(object sender, SizeChangedEventArgs e)
    {
        if (!e.WidthChanged) return;
        bool narrow = e.NewSize.Width < 950;
        Grid.SetColumnSpan(AlbumHeader, narrow ? 2 : 1);
        Grid.SetRow(Tools, narrow ? 1 : 0);
        Grid.SetColumn(Tools, narrow ? 0 : 1);
        Grid.SetColumnSpan(Tools, narrow ? 2 : 1);
        Tools.HorizontalAlignment = narrow ? HorizontalAlignment.Left : HorizontalAlignment.Right;
        Tools.Margin = new Thickness(0, narrow ? 10 : 0, 0, 0);
    }

    private static string[] Images(DragEventArgs e) =>
        e.Data.GetData(DataFormats.FileDrop) is string[] files
            ? files.Where(f => Path.GetExtension(f).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".bmp").ToArray()
            : [];

    private void HoverFiles(object sender, DragEventArgs e)
    {
        e.Effects = DataContext is MainViewModel { InsideAlbum: true, Importing: false } && Images(e).Length > 0
            ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private async void DropFiles(object sender, DragEventArgs e)
    {
        HoverFiles(sender, e);
        if (e.Effects == DragDropEffects.Copy && DataContext is MainViewModel model)
            await model.DropPhotos(Images(e));
    }
}
