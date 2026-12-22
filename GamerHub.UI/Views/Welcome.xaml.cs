using GamerHub.UI.ViewModels;
using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace GamerHub.UI.Views;

public partial class Welcome : Window
{
    private readonly MainViewModel _model;
    private readonly (string Icon, string Label, string Title, string Text, string Hint)[] _steps;
    private string _folder;
    private int _step;

    public Welcome(Window owner, MainViewModel model)
    {
        InitializeComponent();
        Owner = owner;
        MaxHeight = SystemParameters.WorkArea.Height * .94;
        _model = model;
        _folder = model.Settings.Folder;
        Steam.IsChecked = model.Settings.Steam;
        Capture.IsChecked = model.Settings.Capture;
        if (App.Demo)
        {
            Title = T("GameJournal · Знакомство в демо", "GameJournal · Demo tour");
            Brand.Text += T("   /   Демо · отдельная библиотека", "   /   Demo · separate library");
        }
        var key = model.Settings.Shortcut;
        _steps =
        [
            ("\uE8B7", T("Библиотека","Library"), T("Соберём твою библиотеку", "Build your library"),
                T("Выбери папку, где лежат игры. После знакомства GameJournal найдёт их и начнёт вести дневник.",
                  "Choose your games folder. After the tour GameJournal will scan it and start your journal."),
                T("Можно начать без папки. Для пройденных игр в библиотеке есть кнопка «Без установки».",
                  "You can start without a folder. Use Add uninstalled for past games.")),
            ("\uE768", T("Главная","Home"), T("Запускай игры как обычно", "Play as usual"),
                T("GameJournal заметит запуск и начнёт считать время. При первом запуске статус «Не начата» сменится на «Прохожу». После сеанса можно оценить впечатления.",
                  "GameJournal tracks playtime and moves new games to Playing. Rate a session when you finish."),
                T("Открой игру, чтобы написать рецензию. Статус и обложку можно менять через «•••».",
                  "Open a game to write a review. Use ••• to change its status or cover.")),
            ("\uEB9F", T("Галерея","Gallery"), T("Сохраняй любимые моменты", "Capture your favorite moments"),
                T($"Нажми {key} во время игры, чтобы сохранить снимок в её папку. В открытую папку можно перетащить и старые снимки.",
                  $"Press {key} during a game to save a screenshot to its folder. Drag older screenshots into an open folder."),
                T("На снимке будет весь монитор игры, включая другие окна. Клавишу и папку можно поменять в настройках.",
                  "Captures include other windows on the same display. Change the key or folder in Settings.")),
            ("\uE8FD", T("Тир-листы","Tier lists"), T("Составь свой рейтинг", "Make your own rankings"),
                T("Выбери игры или загрузи картинки, перетаскивай их между тирами и меняй порядок внутри ряда.",
                  "Choose games or upload images, drag them between tiers and reorder each row."),
                T("Сохрани результат в PNG или JPEG. В картинке будут только тиры и игры.", "Export a clean PNG or JPEG with just the tiers and games.")),
            ("\uE9D2", T("Статистика","Stats"), T("Посмотри, как прошла неделя", "Look back at your week"),
                T("В статистике можно выбрать период, сравнить время по жанрам и посмотреть настроение по дням.",
                  "Choose a period, compare playtime by genre and see your mood by day."),
                App.Demo ? T("В демо учёт времени отключён. Закрой окно и снова запусти демо, чтобы начать с нуля.",
                    "Tracking is off in demo mode. Close and reopen the demo to start fresh.")
                    : T("После игры оцени сеанс, чтобы отметить настроение в календаре.", "Rate a session after playing to record your mood on the calendar."))
        ];
        RenderStep();
    }

    private void RenderStep()
    {
        var item = _steps[_step];
        Step.Text = $"{_step + 1} / {_steps.Length}";
        Heading.Text = item.Title;
        Description.Text = item.Text;
        Hint.Text = item.Hint;
        Paths.Visibility = _step == 0 ? Visibility.Visible : Visibility.Collapsed;
        Capture.Visibility = _step == 2 ? Visibility.Visible : Visibility.Collapsed;
        Previous.Visibility = _step == 0 ? Visibility.Collapsed : Visibility.Visible;
        var last = _step == _steps.Length - 1;
        Next.Content = last ? T("Готово", "Finish") : T("Далее  →", "Next  →");
        Skip.Visibility = last ? Visibility.Hidden : Visibility.Visible;
        Progress.Children.Clear();
        Icons.Children.Clear();
        for (int i = 0; i < _steps.Length; i++)
        {
            Progress.Children.Add(new Border { Background = i <= _step ? Brushes.MediumPurple : Brushes.DarkSlateBlue,
                CornerRadius = new CornerRadius(2), Height = 4, Margin = new Thickness(2, 0, 2, 0) });
            var panel = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Opacity = i == _step ? 1 : .55 };
            panel.Children.Add(new TextBlock { Text = _steps[i].Icon, FontFamily = new FontFamily("Segoe MDL2 Assets"),
                FontSize = i == _step ? 37 : 23, Foreground = i == _step ? Brushes.Aquamarine : Brushes.White, HorizontalAlignment = HorizontalAlignment.Center });
            panel.Children.Add(new TextBlock { Text = _steps[i].Label, FontSize = 12, Margin = new Thickness(0,10,0,0), HorizontalAlignment = HorizontalAlignment.Center });
            Icons.Children.Add(panel);
        }
        Folder.Text = _folder.Length == 0 ? T("Выбрать папку с играми…", "Choose games folder…") : _folder;
        Clear.Visibility = _folder.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void ClearFolder(object sender, RoutedEventArgs e) { _folder = ""; RenderStep(); }
    private void Choose(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog();
        if (dialog.ShowDialog(this) == true) { _folder = dialog.FolderName; RenderStep(); }
    }
    private void Back(object sender, RoutedEventArgs e) { _step--; RenderStep(); }
    private void Advance(object sender, RoutedEventArgs e)
    {
        if (_step == _steps.Length - 1) Finish(sender, e);
        else { _step++; RenderStep(); }
    }
    private void Finish(object sender, RoutedEventArgs e)
    {
        var settings = _model.Settings;
        var previous = (settings.Folder, settings.Steam, settings.Capture);
        settings.Folder = _folder;
        settings.Steam = Steam.IsChecked == true;
        settings.Capture = Capture.IsChecked == true;
        try { settings.Save(_model.DataFolder); DialogResult = true; }
        catch (Exception ex)
        {
            (settings.Folder, settings.Steam, settings.Capture) = previous;
            Hint.Text = ex.Message;
        }
    }
}
