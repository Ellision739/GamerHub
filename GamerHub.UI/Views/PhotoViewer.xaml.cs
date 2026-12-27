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
    private readonly Action<Photo>? _favorite;
    private readonly Func<Guid, string, string>? _rename;
    public bool Renamed { get; private set; }

    public PhotoViewer(Photo[] photos, Photo start, Func<Guid, string, string>? rename, Action<Photo>? favorite = null)
    {
        InitializeComponent();
        _favorite = favorite;
        if (favorite == null) Like.Visibility = Visibility.Collapsed;
        _rename = rename;
        if (rename == null) Edit.Visibility = Visibility.Collapsed;
        _index = Array.FindIndex(photos, p => p.Image.Id == start.Image.Id);
        _photos = _index < 0 ? [start] : photos;
        if (_index < 0) _index = 0;
        Prev.Visibility = Next.Visibility = _photos.Length > 1 ? Visibility.Visible : Visibility.Collapsed;
        Loaded += (_, _) => Step(0);
        Closed += (_, _) => { _request++; Picture.Source = null; };
    }

    private void LikePhoto(object sender, RoutedEventArgs e) => _favorite?.Invoke(_photos[_index]);

    private void Previous(object sender, RoutedEventArgs e) => Step(-1);
    private void Forward(object sender, RoutedEventArgs e) => Step(1);

    private void BeginRename(object sender, RoutedEventArgs e)
    {
        if (_rename == null) return;
        TitleBar.Visibility = Visibility.Collapsed;
        Editor.Visibility = Visibility.Visible;
        Prev.IsEnabled = Next.IsEnabled = false;
        NewName.Text = _photos[_index].Name;
        NewName.Focus();
        NewName.SelectAll();
    }

    private void CancelRename(object sender, RoutedEventArgs e)
    {
        NameError.Text = "";
        Editor.Visibility = Visibility.Collapsed;
        TitleBar.Visibility = Visibility.Visible;
        Prev.IsEnabled = Next.IsEnabled = true;
        Focus();
    }

    private void SaveRename(object sender, RoutedEventArgs e)
    {
        if (_rename == null) return;
        var photo = _photos[_index];
        try
        {
            if (photo.Name != NewName.Text.Trim())
            {
                photo.Image.FilePath = _rename(photo.Image.Id, NewName.Text.Trim());
                Title = Caption.Text = photo.Name;
                Renamed = true;
                if (Picture.Source == null) Step(0);
            }
            CancelRename(sender, e);
        }
        catch (Exception ex)
        {
            NameError.Text = ex.GetBaseException().Message;
            NewName.Focus();
        }
    }

    private void KeyPressed(object sender, KeyEventArgs e)
    {
        if (Editor.Visibility == Visibility.Visible)
        {
            if (e.Key == Key.Escape) CancelRename(sender, e);
            else if (e.Key == Key.Enter && NewName.IsKeyboardFocused) SaveRename(sender, e);
            else return;
        }
        else if (e.Key is Key.Add or Key.OemPlus) ZoomIn(sender, e);
        else if (e.Key is Key.Subtract or Key.OemMinus) ZoomOut(sender, e);
        else if (e.Key is Key.D0 or Key.NumPad0) Fit(sender, e);
        else if (e.Key == Key.F2) BeginRename(sender, e);
        else if (e.Key == Key.Escape) Close();
        else if (e.Key is Key.Left or Key.Right && _photos.Length > 1) Step(e.Key == Key.Left ? -1 : 1);
        else return;
        e.Handled = true;
    }

    private async void Step(int delta)
    {
        ResetView();
        ZoomTools.IsEnabled = false;
        var request = ++_request;
        _index = (_index + delta + _photos.Length) % _photos.Length;
        var photo = _photos[_index];
        Title = Caption.Text = photo.Name;
        Like.Content = photo;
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
                using var stream = File.Open(photo.Image.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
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
            Metadata.Text += $"   ·   {bitmap.PixelWidth} × {bitmap.PixelHeight}";
            ZoomTools.IsEnabled = true;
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
