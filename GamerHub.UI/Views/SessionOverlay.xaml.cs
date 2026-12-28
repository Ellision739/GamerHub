using GamerHub.UI.Helpers;
using GamerHub.UI.Services;
using GamerHub.UI.ViewModels;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace GamerHub.UI.Views;

public sealed record OverlayFrame(GameCard? Game, long? Seconds, long Today,
    long Total, DateTime LocalTime, long? Recording, CaptureShortcut? PhotoKey, CaptureShortcut? MovieKey,
    CaptureShortcut ToggleKey, bool Preview);

public partial class SessionOverlay : Window
{
    private readonly nint _handle;
    private GameCard? _displayedGame;
    private static readonly Brush Pink = new SolidColorBrush(Color.FromRgb(255, 134, 165));
    private static readonly Brush Mint = new SolidColorBrush(Color.FromRgb(104, 231, 209));

    public SessionOverlay()
    {
        InitializeComponent();
        _handle = new WindowInteropHelper(this).EnsureHandle();
        // The entire layered window is transparent to mouse input, including its painted pixels.
        const int extendedStyle = -20, transparent = 0x20, toolWindow = 0x80, noActivate = 0x08000000;
        var flags = GetWindowLong(_handle, extendedStyle) | transparent | toolWindow | noActivate;
        SetWindowLong(_handle, extendedStyle, flags);
        if ((GetWindowLong(_handle, extendedStyle) & flags) != flags)
        {
            Close();
            throw new InvalidOperationException(T("Не удалось включить оверлей.", "Could not enable the overlay."));
        }
    }

    private static string Time(long seconds) => $"{seconds / 3600:00}:{seconds / 60 % 60:00}:{seconds % 60:00}";

    public void Present(nint target, OverlayCorner corner, bool compact, OverlayFrame frame)
    {
        if (!GetClientRect(target, out var rect) || IsIconic(target) || !IsWindowVisible(target))
        {
            Hide();
            return;
        }
        var origin = new Drawing.Point();
        if (!ClientToScreen(target, ref origin)) { Hide(); return; }
        var area = Drawing.Rectangle.Intersect(Forms.Screen.FromHandle(target).Bounds,
            new Drawing.Rectangle(origin, rect.Size));
        if (area.Width <= 0 || area.Height <= 0) { Hide(); return; }

        bool recording = frame.Recording.HasValue;
        var dpi = VisualTreeHelper.GetDpi(this);
        if (area.Width < 384 * dpi.DpiScaleX || area.Height < 208 * dpi.DpiScaleY) compact = true;
        Width = compact ? (recording ? 316 : 202) : 352;
        Height = compact ? 38 : 176;
        Full.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        Mini.Visibility = compact ? Visibility.Visible : Visibility.Collapsed;
        var elapsed = frame.Seconds.HasValue ? Time(frame.Seconds.Value) : "––:––:––";
        var rec = recording ? "● REC  " + Time(frame.Recording!.Value) : "";
        Clock.Text = MiniClock.Text = frame.LocalTime.ToString("HH:mm");
        Elapsed.Text = MiniElapsed.Text = elapsed;
        MiniVideo.Visibility = recording ? Visibility.Visible : Visibility.Collapsed;
        MiniVideo.Text = rec;
        if (!compact)
        {
            if (!ReferenceEquals(frame.Game, _displayedGame) || GameTitle.Text.Length == 0)
            {
                _displayedGame = frame.Game;
                GameTitle.Text = frame.Game?.Title ?? "GameJournal";
                Initials.Text = frame.Game?.Initials ?? "GJ";
                PreviewImage.SetPath(Art, frame.Game?.Cover);
            }
            StateText.Text = recording ? "REC   " + Time(frame.Recording!.Value) :
                frame.Preview ? T("ПРЕДПРОСМОТР", "PREVIEW") : T("СЕЙЧАС В ИГРЕ", "NOW PLAYING");
            StateText.Foreground = Light.Fill = recording ? Pink : Mint;
            Today.Text = TextFormatters.FormatTimeSpan(TimeSpan.FromSeconds(frame.Today));
            Total.Text = TextFormatters.FormatTimeSpan(TimeSpan.FromSeconds(frame.Total));
            PhotoHint.Visibility = frame.PhotoKey.HasValue ? Visibility.Visible : Visibility.Collapsed;
            VideoHint.Visibility = frame.MovieKey.HasValue ? Visibility.Visible : Visibility.Collapsed;
            VideoIcon.Text = recording ? "\uE71A" : "\uE714";
            ShotKey.Text = frame.PhotoKey.ToString();
            VideoKey.Text = frame.MovieKey.ToString();
            OverlayKey.Text = frame.ToggleKey.ToString();
            ToggleHint.Text = frame.Preview ? T("В игре", "In game") : T("Скрыть", "Hide");
        }

        var width = (int)Math.Ceiling(Width * dpi.DpiScaleX);
        var height = (int)Math.Ceiling(Height * dpi.DpiScaleY);
        var point = Position(area, corner, width, height, (int)Math.Round(16 * dpi.DpiScaleX));
        if (point == null) { Hide(); return; }
        const uint noActivate = 0x0010;
        if (!SetWindowPos(_handle, -1, point.Value.X, point.Value.Y, width, height, noActivate))
        {
            Hide();
            return;
        }
        if (!IsVisible) Show();
    }

    public static Drawing.Point? Position(Drawing.Rectangle area, OverlayCorner corner, int width, int height, int margin)
    {
        var dx = area.Width - width;
        var dy = area.Height - height;
        if (dx < 0 || dy < 0) return null;
        int padX = Math.Min(dx / 2, margin), padY = Math.Min(dy / 2, margin);
        return new Drawing.Point(area.Left + (corner is OverlayCorner.TopLeft or OverlayCorner.BottomLeft ? padX : dx - padX),
            area.Top + (corner is OverlayCorner.TopLeft or OverlayCorner.TopRight ? padY : dy - padY));
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern int GetWindowLong(nint hwnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] private static extern int SetWindowLong(nint hwnd, int index, int style);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int w, int h, uint flags);
    [DllImport("user32.dll")] private static extern bool IsIconic(nint hwnd);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint hwnd);
    [DllImport("user32.dll")] private static extern bool GetClientRect(nint hwnd, out Drawing.Rectangle rect);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(nint hwnd, ref Drawing.Point point);
}
