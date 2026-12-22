using GamerHub.UI.ViewModels;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace GamerHub.UI.Views;

public partial class SessionRating : Window
{
    private readonly Action<byte?, string> _save;
    private readonly string[] _moods = [T("Без оценки", "Unrated"), T("Ужасно", "Awful"),
        T("Так себе", "Disappointing"), T("Нормально", "Okay"), T("Здорово", "Great"), T("Восторг!", "Amazing!")];
    private readonly Brush _gold = new SolidColorBrush(Color.FromRgb(255, 207, 97));
    private readonly Brush _muted = new SolidColorBrush(Color.FromRgb(136, 122, 164));
    private byte? _rating;

    public SessionRating(Play play, Action<byte?, string> save)
    {
        InitializeComponent();
        _save = save;
        DataContext = play;
        MaxHeight = SystemParameters.WorkArea.Height * .94;
        Title = T("Игровой сеанс", "Game session");
        Question.Text = T("Как прошла игра?", "How was your session?");
        Label.Text = T("Впечатления", "Session notes");
        AutomationProperties.SetLabeledBy(Notes, Label);
        Notes.Text = play.Entry.Comment ?? "";
        Notes.CaretIndex = Notes.Text.Length;
        Picker.Picked += emoji =>
        {
            var start = Notes.SelectionStart;
            Notes.SelectedText = emoji;
            Notes.Select(start + emoji.Length, 0);
            Notes.Focus();
        };
        _rating = play.Entry.Rating is >= 1 and <= 5 ? play.Entry.Rating : null;
        for (byte i = 1; i <= 5; i++)
        {
            var value = i;
            var button = new Button
            {
                Width = 54, Height = 50, Padding = new Thickness(0), Margin = new Thickness(2, 0, 2, 0),
                FontFamily = new FontFamily("Segoe UI Symbol"), FontSize = 34,
                FontWeight = FontWeights.Normal, Background = Brushes.Transparent
            };
            AutomationProperties.SetName(button, _moods[i]);
            button.MouseEnter += (_, _) => RenderRating(value);
            button.Click += (_, _) => { _rating = value; RenderRating(); };
            Stars.Children.Add(button);
        }
        RenderRating();
    }

    private void RenderRating(byte? preview = null)
    {
        int value = preview ?? _rating ?? 0;
        for (int i = 0; i < Stars.Children.Count; i++)
        {
            var star = (Button)Stars.Children[i];
            star.Foreground = i < value ? _gold : _muted;
            star.Content = i < value ? "★" : "☆";
        }
        Mood.Content = _moods[value] + (_rating.HasValue && preview == null ? "   ×" : "");
        Mood.IsHitTestVisible = Mood.Focusable = _rating.HasValue;
        Mood.ToolTip = _rating.HasValue ? T("Убрать оценку", "Clear rating") : null;
    }

    private void EndPreview(object sender, MouseEventArgs e) => RenderRating();
    private void Clear(object sender, RoutedEventArgs e) { _rating = null; RenderRating(); }
    private void KeyPressed(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || Keyboard.Modifiers != ModifierKeys.Control) return;
        e.Handled = true;
        Save(sender, e);
    }

    private void Save(object sender, RoutedEventArgs e)
    {
        try
        {
            _save(_rating, Notes.Text);
            DialogResult = true;
        }
        catch (Exception ex)
        {
            Error.Text = ex.GetBaseException().Message;
            Error.Visibility = Visibility.Visible;
        }
    }
}
