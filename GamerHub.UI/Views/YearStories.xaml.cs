using GamerHub.UI.Helpers;
using GamerHub.UI.Services;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace GamerHub.UI.Views;

public partial class YearStories : Window
{
    private sealed record Slide(string Label, string Value, string Caption, string Icon, string Color,
        string? Cover = null, long[]? Months = null, (string Label, string Value)[]? Rows = null);

    private readonly List<Slide> _slides;
    private readonly List<Border> _progress = [];
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(50) };
    private readonly Stopwatch _elapsed = new();
    private const int SlideSeconds = 9;
    private int _index;
    private bool _paused = !SystemParameters.ClientAreaAnimation;

    public YearStories(Window owner, YearReview review)
    {
        InitializeComponent();
        Owner = owner;
        Title = T($"Итоги {review.Year} года", $"Your {review.Year} in games");
        Brand.Text = review.Sample ? T("ДЕМО   /   ПРИМЕР ДАННЫХ", "DEMO   /   SAMPLE DATA") : $"GameJournal    ✦    {review.Year}";
        var scale = Math.Min(1, (SystemParameters.WorkArea.Height - 64) / 754);
        Width = 520 * scale + 16;
        Height = 754 * scale + 39;
        _slides = Build(review).ToList();
        foreach (var _ in _slides)
        {
            var fill = new Border { Background = Brushes.White, CornerRadius = new CornerRadius(3),
                RenderTransform = new ScaleTransform(0, 1) };
            _progress.Add(fill);
            Timeline.Children.Add(new Border { Background = Paint("#36FFFFFF"), CornerRadius = new CornerRadius(3),
                Margin = new Thickness(2, 0, 2, 0), Child = fill });
        }
        Loaded += (_, _) => ShowPage(0);
        Activated += (_, _) => { if (!_paused && _index < _slides.Count - 1) _elapsed.Start(); };
        Deactivated += (_, _) => _elapsed.Stop();
        Closed += (_, _) => _timer.Stop();
        _timer.Tick += (_, _) =>
        {
            if (!review.Sample && YearReview.AvailableYear(DateTime.Today) != review.Year) { Close(); return; }
            if (_index == _slides.Count - 1) return;
            var part = _elapsed.Elapsed.TotalSeconds / SlideSeconds;
            ((ScaleTransform)_progress[_index].RenderTransform).ScaleX = Math.Min(1, part);
            if (part >= 1 && _index < _slides.Count - 1) ShowPage(_index + 1);
        };
        _timer.Start();
    }

    private static string Time(long seconds) => TextFormatters.FormatTimeSpan(TimeSpan.FromSeconds(seconds));
    private static string Date(DateTime day) => day.ToString(Locale.English ? "MMMM d" : "d MMMM", Locale.Culture);
    private static SolidColorBrush Paint(string hex) => new((Color)ColorConverter.ConvertFromString(hex));

    private static IEnumerable<Slide> Build(YearReview r)
    {
        var summary = new (string, string)[]
        {
            (T("Добавлено игр", "Games added"), r.Added.ToString()),
            (T("Снимков в галерее", "Gallery shots"), r.Screenshots.ToString())
        };
        if (r.Games.Length == 0)
        {
            yield return new(T("ТВОЙ ИГРОВОЙ ГОД", "YOUR YEAR IN GAMES"), r.Year.ToString(),
                T("За этот год нет записанных сеансов. Вот что осталось в дневнике.",
                  "No sessions were recorded this year. Here’s what’s in your journal."),
                "\uE8B7", "#B49AFF", Rows: summary);
            yield break;
        }

        yield return new(T($"ТВОЙ ИГРОВОЙ {r.Year}", $"YOUR {r.Year} IN GAMES"), Time(r.Total),
            T("в играх за год", "of playtime this year"),
            "\uE916", "#B59BFF", Rows: [(T("Дней с играми", "Active days"), r.Days.ToString()),
                (T("Запусков", "Sessions started"), r.TimeOfDay.Sum().ToString())]);

        var best = r.Games[0];
        var share = Math.Round(100d * best.Seconds / r.Total);
        yield return new(T("БОЛЬШЕ ВСЕГО ВРЕМЕНИ", "MOST PLAYED"), best.Game.Title,
            T($"{Time(best.Seconds)}  ·  {share}% всего игрового времени", $"{Time(best.Seconds)}  ·  {share}% of your playtime"),
            "\uE734", "#FFC778", best.Game.Cover,
            Rows: r.Games.Skip(1).Take(2).Select((g,i) => ($"0{i+2}   {g.Game.Title}", Time(g.Seconds))).ToArray());

        int peak = Array.IndexOf(r.Months, r.Months.Max());
        var month = Locale.Culture.DateTimeFormat.GetMonthName(peak + 1);
        yield return new(T("САМЫЙ АКТИВНЫЙ МЕСЯЦ", "BUSIEST MONTH"), Locale.Culture.TextInfo.ToTitleCase(month),
            T($"{Time(r.Months[peak])} в играх за месяц", $"{Time(r.Months[peak])} played in one month"),
            "", "#62EAD0", Months: r.Months);

        var longest = r.Sessions[0];
        yield return new(T("САМЫЙ ДОЛГИЙ СЕАНС", "LONGEST SESSION"), Time(longest.Seconds),
            $"{longest.Game.Title}\n{Date(longest.Start)}", "hourglass", "#FF9FB5", longest.Game.Cover);

        if (r.TimeOfDay.Any(count => count > 0))
        {
            int slot = Array.IndexOf(r.TimeOfDay, r.TimeOfDay.Max());
            string[] labels = [T("Ночь", "Night"), T("Утро", "Morning"), T("День", "Afternoon"), T("Вечер", "Evening")];
            yield return new(T("ЛЮБИМОЕ ВРЕМЯ ДЛЯ ИГР", "YOUR FAVORITE TIME"), labels[slot],
                T($"Чаще всего ты начинал играть с {slot * 6:00}:00 до {(slot + 1) * 6:00}:00.",
                  $"Most of your sessions started between {slot * 6:00}:00 and {(slot + 1) * 6:00}:00."),
                slot is 0 or 3 ? "\uE708" : "\uE706", "#8BCBFF",
                Rows: [(T("Начато сеансов", "Sessions started"), r.TimeOfDay[slot].ToString())]);
        }

        var days = TextFormatters.GetDeclension(r.Streak, T("день", "day"), T("дня", "days"), T("дней", "days"));
        yield return new(T("ЛУЧШАЯ СЕРИЯ", "LONGEST STREAK"), $"{r.Streak} {days}",
            T("подряд в играх", "of playing in a row"), "\uE945", "#F8B477",
            Rows: [(T("Дней с играми", "Active days"), r.Days.ToString()),
                (T("Рекорд за день", "Busiest day"), $"{Date(r.BestDay!.Value)}   ·   {Time(r.BestDaySeconds)}")]);

        yield return new(T("ТВОЙ ДНЕВНИК", "YOUR JOURNAL"), Time(r.Total),
            T($"Вот каким получился твой {r.Year} год.", $"That’s your {r.Year} in games."),
            "\uE735", "#AC94FF", Rows: [(T("Разных игр", "Games played"), r.Games.Length.ToString()), .. summary]);
    }

    private void ShowPage(int index)
    {
        _index = Math.Clamp(index, 0, _slides.Count - 1);
        _elapsed.Reset();
        var page = _slides[_index];
        var accent = Paint(page.Color);
        Sky.Background = new LinearGradientBrush(Color.FromRgb(32, 24, 58), Color.FromRgb(17, 15, 32), 83);
        Halo.Fill = new RadialGradientBrush(accent.Color, Color.FromArgb(0, accent.Color.R, accent.Color.G, accent.Color.B));
        Arc.Stroke = Kicker.Foreground = Symbol.Foreground = accent;
        Symbol.Text = page.Icon == "hourglass" ? "" : page.Icon;
        Hourglass.Visibility = page.Icon == "hourglass" ? Visibility.Visible : Visibility.Collapsed;
        Poster.Visibility = Visibility.Collapsed;
        if (File.Exists(page.Cover))
        {
            var source = new Converters.ThumbnailConverter().Convert(page.Cover, typeof(BitmapImage), null!, Locale.Culture);
            if (source is BitmapSource image)
            {
                Poster.Background = new ImageBrush(image) { Stretch = Stretch.UniformToFill };
                Poster.Visibility = Visibility.Visible;
            }
        }
        Stars.Visibility = Emblem.Visibility = page.Months == null ? Visibility.Visible : Visibility.Collapsed;
        Chart.Children.Clear();
        if (page.Months is { } months)
        {
            var max = months.Max();
            for (int i = 0; i < months.Length; i++)
            {
                var cell = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom };
                cell.Children.Add(new Border { Height = Math.Max(4, 176d * months[i] / max), Margin = new Thickness(4,0,4,10),
                    Background = accent, Opacity = months[i] == max ? 1 : months[i] > 0 ? .55 : .18, CornerRadius = new CornerRadius(6) });
                cell.Children.Add(new TextBlock { Text = Locale.Culture.DateTimeFormat.GetAbbreviatedMonthName(i + 1).TrimEnd('.'),
                    TextAlignment = TextAlignment.Center, FontSize = 12 });
                Chart.Children.Add(cell);
            }
        }
        Kicker.Text = page.Label;
        Headline.Text = page.Value;
        Caption.Text = page.Caption;
        Highlights.Children.Clear();
        foreach (var (label, value) in page.Rows ?? [])
        {
            var row = new DockPanel { Margin = new Thickness(6,5,6,5) };
            var number = new TextBlock { Text = value, FontWeight = FontWeights.Bold, Foreground = accent };
            DockPanel.SetDock(number, Dock.Right);
            row.Children.Add(number);
            row.Children.Add(new TextBlock { Text = label, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0,0,8,0) });
            Highlights.Children.Add(row);
        }
        Index.Text = $"{_index + 1:00}   /   {_slides.Count:00}";
        for (int i = 0; i < _progress.Count; i++)
            ((ScaleTransform)_progress[i].RenderTransform).ScaleX = i < _index ? 1 : 0;
        Previous.IsEnabled = _index > 0;
        Forward.Content = _index == _slides.Count - 1 ? T("Готово", "Done") : T("Далее  →", "Next  →");
        UpdatePlayback();
        if (SystemParameters.ClientAreaAnimation)
        {
            Page.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(240)));
            var offset = new TranslateTransform();
            Page.RenderTransform = offset;
            offset.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(16, 0, TimeSpan.FromMilliseconds(300))
                { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } });
        }
    }

    private void UpdatePlayback()
    {
        var last = _index == _slides.Count - 1;
        Pause.Visibility = _slides.Count == 1 ? Visibility.Collapsed : Visibility.Visible;
        Pause.Content = last ? T("↻  Сначала", "↻  Replay") :
            _paused ? T("▶  Продолжить", "▶  Resume") : T("Ⅱ   Пауза", "Ⅱ   Pause");
        if (last)
        {
            _elapsed.Stop();
            ((ScaleTransform)_progress[_index].RenderTransform).ScaleX = 1;
        }
        else if (_paused) _elapsed.Stop();
        else if (IsActive) _elapsed.Start();
    }

    private void Toggle(object sender, RoutedEventArgs e)
    {
        if (_index == _slides.Count - 1) { ShowPage(0); return; }
        _paused = !_paused;
        UpdatePlayback();
    }
    private void Back(object sender, RoutedEventArgs e) => ShowPage(_index - 1);
    private void Next(object sender, RoutedEventArgs e)
    {
        if (_index == _slides.Count - 1) Close();
        else ShowPage(_index + 1);
    }
    private void Tap(object sender, MouseButtonEventArgs e)
    {
        if (e.GetPosition(this).X < ActualWidth / 2) Back(sender, e);
        else Next(sender, e);
    }
    private void KeyPressed(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Space: Toggle(sender, e); break;
            case Key.Left: Back(sender, e); break;
            case Key.Right: Next(sender, e); break;
            case Key.Escape: Close(); break;
            default: return;
        }
        e.Handled = true;
    }
}
