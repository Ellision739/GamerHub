using SkiaSharp;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GamerHub.UI.Views;

public partial class EmojiPicker : UserControl
{
    public event Action<string>? Picked;

    public EmojiPicker()
    {
        InitializeComponent();
        Faces.Content = Emoji("😄", 21);
    }

    private void Toggle(object sender, RoutedEventArgs e)
    {
        if (FaceGrid.Children.Count == 0)
        {
            foreach (var face in "😄 😍 😂 🤔 😢 😡 😎 😱 🤯 🥳 😅 😴 👍 👎 ❤ 🔥 🎮 🏆 ✨ 👀 💀 ⭐ 💜 💯".Split(' '))
            {
                var button = new Button { Content = Emoji(face, 28), Background = Brushes.Transparent,
                    Padding = new Thickness(6), Focusable = false, Margin = new Thickness(2) };
                button.Click += (_, _) =>
                {
                    Emojis.IsOpen = false;
                    Picked?.Invoke(face);
                };
                FaceGrid.Children.Add(button);
            }
        }
        Emojis.IsOpen = !Emojis.IsOpen;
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
}
