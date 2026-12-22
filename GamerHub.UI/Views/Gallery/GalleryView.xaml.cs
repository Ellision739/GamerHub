using GamerHub.UI.ViewModels;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace GamerHub.UI.Views.Gallery;

public partial class GalleryView : UserControl
{
    public GalleryView() => InitializeComponent();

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
