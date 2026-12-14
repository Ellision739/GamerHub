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
    public const string Images = "Изображения|*.png;*.jpg;*.jpeg;*.bmp";
    public static string? PickExe()
    {
        var picker = new OpenFileDialog { Filter = "Приложения|*.exe" };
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
            var pick = new Button { Content = "Выбрать", Margin = new Thickness(6,0,0,0) };
            DockPanel.SetDock(pick, Dock.Right);
            row.Children.Add(pick);
            var text = new TextBox { Text = value ?? "", IsReadOnly = true };
            if (image || label.StartsWith("EXE для запуска", StringComparison.Ordinal))
            {
                var clear = new Button { Content = "×", Margin = new Thickness(6,0,0,0) };
                clear.Click += (_, _) => text.Clear();
                DockPanel.SetDock(clear, Dock.Right);
                row.Children.Add(clear);
            }
            row.Children.Add(text);
            pick.Click += (_, _) =>
            {
                var picker = new OpenFileDialog { Filter = image ? Images : "Приложения|*.exe" };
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
        var form = new Form("Карточка игры");
        var name = form.Field("Название", new TextBox { Text = game.Title });
        var file = form.FileField("EXE для учёта времени", game.ExecutablePath);
        var launcher = form.FileField("EXE для запуска · по умолчанию тот же", game.LaunchPath);
        var cover = form.FileField("Своя обложка", game.CoverImagePath, true);
        var status = form.Field("Статус", new ComboBox { ItemsSource = GameCard.Statuses, SelectedIndex = (int)game.Status });
        var genre = form.Field("Жанр", new TextBox { Text = game.Genre ?? "", MaxLength = 40 });
        var collection = form.Field("Коллекция", new TextBox { Text = game.Collection ?? "" });
        var score = form.Field("Оценка игры", new ComboBox { ItemsSource = Scores(10), SelectedIndex = game.Score ?? 0 });
        var review = form.Field("Рецензия и заметки", Notes(game.Review));
        form.Submit("Сохранить", () =>
        {
            if (string.IsNullOrWhiteSpace(name.Text)) throw new InvalidOperationException("Укажите название.");
            save(new Game
            {
                Id = game.Id, Title = name.Text, ExecutablePath = file.Text, LaunchPath = launcher.Text,
                CoverImagePath = cover.Text, Collection = collection.Text, Review = review.Text,
                Status = (GameStatus)status.SelectedIndex, Score = Score(score),
                Genre = genre.Text, MarkedRemoved = game.MarkedRemoved && game.ExecutablePath == file.Text,
                Hidden = game.Hidden, IsFavorite = game.IsFavorite
            });
        });
    }

    private static string[] Scores(int max) => ["Без оценки", .. Enumerable.Range(1, max).Select(i => $"{i} / {max}")];
    private static byte? Score(ComboBox score) => score.SelectedIndex > 0 ? (byte)score.SelectedIndex : null;
    private static TextBox Notes(string? text) => new() { Text = text ?? "", Height = 90, AcceptsReturn = true,
        TextWrapping = TextWrapping.Wrap, VerticalContentAlignment = VerticalAlignment.Top, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

    public static void Rate(Play play, Action<byte?, string> save)
    {
        var form = new Form(play.Game.Title);
        var rating = form.Field($"{play.Date}   ·   {play.Time}     Как прошла игра?",
            new ComboBox { ItemsSource = Scores(5), SelectedIndex = play.Entry.Rating ?? 0 });
        var notes = form.Field("Заметка о сеансе", Notes(play.Entry.Comment));
        form.Submit("Сохранить", () => save(Score(rating), notes.Text));
    }

    public static GameCard? SelectGame(GameCard[] games)
    {
        if (games.Length == 0) throw new InvalidOperationException("Сначала добавьте игру в библиотеку.");
        var form = new Form("Импорт снимков");
        var picker = form.Field("Игра", new ComboBox { ItemsSource = games, DisplayMemberPath = "Title", SelectedIndex = 0 });
        GameCard? result = null;
        form.Submit("Продолжить", () => result = (GameCard)picker.SelectedItem);
        return result;
    }

    public static void Preview(Photo photo)
    {
        if (!File.Exists(photo.Image.FilePath)) throw new FileNotFoundException("Снимок не найден.");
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
