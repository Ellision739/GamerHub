using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using GamerHub.UI.ViewModels;

namespace GamerHub.UI.Views;

public partial class PhotoViewer : Window
{
    private readonly Photo[] _photos;
    private readonly SemaphoreSlim _decoder = new(1);
    private int _index;
    private int _request;

    public PhotoViewer(Photo[] photos, Photo start)
    {
        InitializeComponent();
        _index = Array.FindIndex(photos, p => p.Image.Id == start.Image.Id);
        _photos = _index < 0 ? [start] : photos;
        if (_index < 0) _index = 0;
        Prev.Visibility = Next.Visibility = _photos.Length > 1 ? Visibility.Visible : Visibility.Collapsed;
        Loaded += (_, _) => Step(0);
        Closed += (_, _) => { _request++; Picture.Source = null; };
    }

    private void Previous(object sender, RoutedEventArgs e) => Step(-1);
    private void Forward(object sender, RoutedEventArgs e) => Step(1);

    private void KeyPressed(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) Close();
        else if (e.Key is Key.Left or Key.Right && _photos.Length > 1) Step(e.Key == Key.Left ? -1 : 1);
        else return;
        e.Handled = true;
    }

    private async void Step(int delta)
    {
        var request = ++_request;
        _index = (_index + delta + _photos.Length) % _photos.Length;
        var photo = _photos[_index];
        Title = Caption.Text = photo.Name;
        Metadata.Text = $"{photo.Game.Title}   ·   {photo.Date}";
        Counter.Text = $"{_index + 1}  /  {_photos.Length}";
        Picture.Source = null;
        Message.Text = T("Загрузка…", "Loading…");
        await _decoder.WaitAsync();
        try
        {
            if (request != _request) return;
            var bitmap = await Task.Run(() =>
            {
                using var stream = File.OpenRead(photo.Image.FilePath);
                var result = new BitmapImage();
                result.BeginInit();
                result.CacheOption = BitmapCacheOption.OnLoad;
                result.StreamSource = stream;
                result.EndInit();
                result.Freeze();
                return result;
            });
            if (request != _request) return;
            Picture.Source = bitmap;
            Message.Text = "";
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or UnauthorizedAccessException
            or ArgumentException or FormatException or InvalidOperationException or System.Runtime.InteropServices.COMException)
        {
            if (request == _request) Message.Text = T("Не удалось открыть снимок", "Could not open screenshot");
        }
        finally { _decoder.Release(); }
    }
}
