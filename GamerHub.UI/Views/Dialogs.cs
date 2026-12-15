using GamerHub.Domain.Entities;
using GamerHub.Domain.Enums;
using GamerHub.UI.ViewModels;
using Microsoft.Win32;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GamerHub.UI.Views;

public static partial class Dialogs
{
    public static string Images => T("Изображения|*.png;*.jpg;*.jpeg;*.bmp", "Images|*.png;*.jpg;*.jpeg;*.bmp");
    public static string? PickExe()
    {
        var picker = new OpenFileDialog { Filter = T("Приложения|*.exe", "Applications|*.exe") };
        return picker.ShowDialog() == true ? picker.FileName : null;
    }

    private sealed class Form : Window
    {
        private readonly StackPanel _fields = new() { Margin = new Thickness(26, 18, 26, 20) };
        public Form(string title)
        {
            Title = title;
            Owner = System.Windows.Application.Current.MainWindow;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(22, 19, 34));
            Foreground = Brushes.White;
            Width = 560;
            MaxHeight = SystemParameters.WorkArea.Height * 0.9;
            SizeToContent = SizeToContent.Height;
            Content = new ScrollViewer { Content = _fields, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            _fields.Children.Add(new TextBlock { Text = title, FontSize = 23, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap });
            PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
        }

        public T Field<T>(string label, T element) where T : FrameworkElement
        {
            _fields.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 14, 0, 6), Foreground = Brushes.Lavender });
            _fields.Children.Add(element);
            return element;
        }
        public TextBox FileField(string label, string? value, bool image = false)
        {
            var row = Field(label, new DockPanel());
            var pick = new Button { Content = T("Обзор…", "Browse…"), Margin = new Thickness(6,0,0,0) };
            DockPanel.SetDock(pick, Dock.Right);
            row.Children.Add(pick);
            var text = new TextBox { Text = value ?? "", IsReadOnly = true };
            if (image)
            {
                var clear = new Button { Content = "×", Margin = new Thickness(6,0,0,0) };
                clear.Click += (_, _) => text.Clear();
                DockPanel.SetDock(clear, Dock.Right);
                row.Children.Add(clear);
            }
            row.Children.Add(text);
            pick.Click += (_, _) =>
            {
                var picker = new OpenFileDialog { Filter = image ? Images : T("Приложения|*.exe", "Applications|*.exe") };
                if (picker.ShowDialog(this) == true) text.Text = picker.FileName;
            };
            return text;
        }

        public void Submit(string label, Action save)
        {
            var button = new Button { Content = label, Style = (Style)FindResource("Primary"), Margin = new Thickness(0,22,0,0) };
            button.Click += (_, _) =>
            {
                try { save(); DialogResult = true; }
                catch (Exception ex) { MessageBox.Show(this, ex.GetBaseException().Message, "GameJournal"); }
            };
            _fields.Children.Add(button);
            ShowDialog();
        }
    }

    public static void EditGame(GameCard card, Action<Game> save)
    {
        var game = card.Data;
        var form = new Form(T("Карточка игры", "Game details"));
        var name = form.Field(T("Название", "Title"), new TextBox { Text = game.Title });
        var file = form.FileField(T("Файл игры (.exe)", "Game file (.exe)"), game.ExecutablePath);
        var cover = form.FileField(T("Своя обложка", "Custom cover"), game.CoverImagePath, true);
        var status = form.Field(T("Статус", "Status"), new ComboBox { ItemsSource = GameCard.Statuses, SelectedIndex = (int)game.Status });
        var genre = form.Field(T("Жанры через запятую · оставьте пустым для автоподбора", "Genres separated by commas · leave blank for automatic lookup"), new TextBox { Text = card.Genres, MaxLength = 240 });
        var score = form.Field(T("Оценка игры", "Game rating"), new ComboBox { ItemsSource = Scores(10), SelectedIndex = game.Score ?? 0 });
        form.Submit(T("Сохранить", "Save"), () =>
        {
            if (string.IsNullOrWhiteSpace(name.Text)) throw new InvalidOperationException(T("Укажите название.", "Enter a title."));
            save(new Game
            {
                Id = game.Id, Title = name.Text, ExecutablePath = file.Text, LaunchPath = file.Text == game.ExecutablePath ? game.LaunchPath : null,
                CoverImagePath = cover.Text, Collection = game.Collection, Review = game.Review,
                Status = (GameStatus)status.SelectedIndex, Score = Score(score),
                Genre = genre.Text == card.Genres ? game.Genre : genre.Text, MarkedRemoved = game.MarkedRemoved && game.ExecutablePath == file.Text,
                Hidden = game.Hidden, IsFavorite = game.IsFavorite
            });
        });
    }

    private static string[] Scores(int max) => [T("Без оценки", "Unrated"), .. Enumerable.Range(1, max).Select(i => $"{i} / {max}")];
    private static byte? Score(ComboBox score) => score.SelectedIndex > 0 ? (byte)score.SelectedIndex : null;
    private static TextBox Notes(string? text) => new() { Text = text ?? "", Height = 90, AcceptsReturn = true,
        TextWrapping = TextWrapping.Wrap, VerticalContentAlignment = VerticalAlignment.Top, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

    public static void Rate(Play play, Action<byte?, string> save)
    {
        var form = new Form(play.Game.Title);
        var rating = form.Field((Locale.English ? $"{play.Date}   ·   {play.Time}     How was your session?" : $"{play.Date}   ·   {play.Time}     Как прошла игра?"),
            new ComboBox { ItemsSource = Scores(5), SelectedIndex = play.Entry.Rating ?? 0 });
        var notes = form.Field(T("Заметка о сеансе", "Session notes"), Notes(play.Entry.Comment));
        form.Submit(T("Сохранить", "Save"), () => save(Score(rating), notes.Text));
    }

    public static void Preview(Photo photo)
    {
        if (!File.Exists(photo.Image.FilePath)) throw new FileNotFoundException(T("Снимок не найден.", "Screenshot not found."));
        var window = new Window
        {
            Title = $"{photo.Game.Title}  ·  {photo.Date}", Owner = System.Windows.Application.Current.MainWindow,
            Background = Brushes.Black, WindowState = WindowState.Maximized,
            Content = new Image { Source = new BitmapImage(new Uri(photo.Image.FilePath)), Stretch = Stretch.Uniform }
        };
        window.KeyDown += (_, e) => { if (e.Key == Key.Escape) window.Close(); };
        window.ShowDialog();
    }
}
