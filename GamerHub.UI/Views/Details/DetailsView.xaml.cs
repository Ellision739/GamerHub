using GamerHub.UI.ViewModels;
using System.IO;
using System.Windows.Media.Imaging;
using SkiaSharp;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace GamerHub.UI.Views.Details;

public partial class DetailsView : UserControl
{
    private bool _ready;
    private const string Prefix = "gj-rtf:1:";

    public DetailsView()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            if (_ready || DataContext is not MainViewModel model) return;
            LoadNote(Editor.Document, model.Note);
            _ready = true;
        };
        Editor.PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.S || Keyboard.Modifiers != ModifierKeys.Control) return;
            e.Handled = true;
            SaveNote(this, e);
        };
        DataObject.AddPastingHandler(Editor, (_, e) =>
        {
            if (e.DataObject.GetDataPresent(DataFormats.UnicodeText)) e.FormatToApply = DataFormats.UnicodeText;
            else e.CancelCommand();
        });
        Faces.Content = Emoji("😄", 21);
        foreach (var face in "😄 😍 😂 🤔 😢 😡 😎 😱 🤯 🥳 😅 😴 👍 👎 ❤ 🔥 🎮 🏆 ✨ 👀 💀 ⭐ 💜 💯".Split(' '))
        {
            var button = new Button { Content = Emoji(face, 28), Background = Brushes.Transparent,
                Padding = new Thickness(6), Focusable = false, Margin = new Thickness(2) };
            button.Click += (_, _) =>
            {
                Emojis.IsOpen = false;
                Editor.Focus();
                Editor.Selection.Text = face;
                Editor.CaretPosition = Editor.Selection.End;
            };
            FaceGrid.Children.Add(button);
        }
    }

    // WPF's TextBlock only renders monochrome outlines of Windows color glyphs.
    private static UIElement Emoji(string text, int size)
    {
        using var typeface = SKTypeface.FromFamilyName("Segoe UI Emoji");
        using var font = new SKFont(typeface, 56);
        using var paint = new SKPaint { IsAntialias = true, Color = SKColors.Gold };
        using var bitmap = new SKBitmap(80, 80, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        font.MeasureText(text, out var bounds, paint);
        canvas.DrawText(text, 40 - bounds.MidX, 40 - bounds.MidY, SKTextAlign.Left, font, paint);
        var source = BitmapSource.Create(bitmap.Width, bitmap.Height, 96, 96, PixelFormats.Pbgra32, null,
            bitmap.GetPixels(), bitmap.ByteCount, bitmap.RowBytes);
        source.Freeze();
        var image = new Image { Width = size, Height = size, Source = source };
        System.Windows.Automation.AutomationProperties.SetName(image, text);
        return image;
    }

    public static string SerializeNote(FlowDocument document)
    {
        var range = new TextRange(document.ContentStart, document.ContentEnd);
        if (range.IsEmpty) return "";
        using var buffer = new MemoryStream();
        range.Save(buffer, DataFormats.Rtf);
        return Prefix + Convert.ToBase64String(buffer.ToArray());
    }

    public static void LoadNote(FlowDocument document, string source)
    {
        var range = new TextRange(document.ContentStart, document.ContentEnd);
        if (source.StartsWith(Prefix, StringComparison.Ordinal))
        {
            try
            {
                using var buffer = new MemoryStream(Convert.FromBase64String(source[Prefix.Length..]));
                range.Load(buffer, DataFormats.Rtf);
                return;
            }
            catch (Exception ex) when (ex is FormatException or ArgumentException or IOException) { }
        }
        range.Text = source;
    }

    private void Changed(object sender, TextChangedEventArgs e)
    {
        if (_ready && DataContext is MainViewModel model) model.NoteChanged(() => SerializeNote(Editor.Document));
    }

    private void Format(object sender, RoutedEventArgs e)
    {
        Editor.Focus();
        if (sender is Button { Tag: RoutedCommand command } && command.CanExecute(null, Editor))
            command.Execute(null, Editor);
    }

    private void ChangeFont(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready || sender is not ComboBox { SelectedItem: ComboBoxItem { Content: string value } }) return;
        Editor.Focus();
        if (sender == Typeface) Editor.Selection.ApplyPropertyValue(TextElement.FontFamilyProperty, new FontFamily(value));
        else Editor.Selection.ApplyPropertyValue(TextElement.FontSizeProperty, double.Parse(value));
    }

    private void ToggleFaces(object sender, RoutedEventArgs e) => Emojis.IsOpen = !Emojis.IsOpen;
    private void SaveNote(object sender, RoutedEventArgs e) => ((MainViewModel)DataContext).FlushNote();
}
