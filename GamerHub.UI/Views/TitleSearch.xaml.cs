using GamerHub.UI.Services;
using GamerHub.UI.ViewModels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace GamerHub.UI.Views;

public partial class TitleSearch : Window
{
    private sealed record Choice(string Title, string Source, AlbumTarget? Album = null, int? RemoteId = null)
    {
        public override string ToString() => Title;
    }
    private readonly AlbumTarget[] _targets = [];
    private readonly SteamGridDbService? _api;
    private readonly bool _create;
    private CancellationTokenSource? _pending;
    public string NameEntered => Query.Text.Trim();
    public AlbumTarget? Album { get; private set; }
    public ExtraGame? Extra { get; private set; }

    private TitleSearch(string title)
    {
        InitializeComponent();
        Title = title;
        Owner = System.Windows.Application.Current.MainWindow;
        Loaded += (_, _) => { Query.Focus(); Refresh(); };
        Closed += (_, _) => _pending?.Cancel();
    }

    public TitleSearch(SteamGridDbService api) : this("Игра вне библиотеки")
    {
        _api = api;
        Prompt.Text = "Название игры";
        Custom.Content = "＋  Добавить свою игру";
    }

    public TitleSearch(AlbumTarget[] targets, bool create) : this(create ? "Создать папку" : "Куда добавить снимки?")
    {
        _targets = targets;
        _create = create;
        Prompt.Text = create ? "Название игры или новой папки" : "Найти игру или папку";
        Custom.Content = create ? "Создать папку" : "＋  Создать папку с этим названием";
    }

    public static IEnumerable<AlbumTarget> Match(IEnumerable<AlbumTarget> items, string term) =>
        items.Where(a => a.Title.Contains(term, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(a => a.Title.Equals(term, StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(a => a.Title.StartsWith(term, StringComparison.OrdinalIgnoreCase)).Take(4);

    private void Changed(object sender, TextChangedEventArgs e)
    {
        if (IsLoaded) Refresh();
    }

    private async void Refresh()
    {
        _pending?.Cancel();
        var term = NameEntered;
        Options.ItemsSource = null;
        if (_api == null)
        {
            var results = Match(_targets, term).Select(a => new Choice(a.Title, a.Standalone ? "Папка" : "Библиотека", a)).ToArray();
            Options.ItemsSource = results;
            Hint.Text = results.Length == 0 ? "Совпадений нет. Можно создать отдельную папку." :
                _create ? "Выберите игру для привязки или введите своё название." : "Выберите папку или игру из списка.";
            Custom.IsEnabled = term.Length > 0;
            return;
        }
        if (term.Length < 3)
        {
            Hint.Text = "Подсказки SteamGridDB появятся после трёх символов.";
            return;
        }
        using var request = new CancellationTokenSource();
        _pending = request;
        Hint.Text = "Поиск в SteamGridDB…";
        try
        {
            await Task.Delay(280, request.Token);
            var results = await _api.SearchAsync(term, request.Token);
            request.Token.ThrowIfCancellationRequested();
            Options.ItemsSource = results.Take(4).Select(g => new Choice(g.Name, "SteamGridDB", RemoteId: g.Id)).ToArray();
            Hint.Text = results.Length > 0 ? "Выберите игру. Обложка загрузится автоматически." : "Нет совпадений. Попробуйте другое название.";
        }
        catch (Exception) when (request.IsCancellationRequested) { }
        catch (Exception) { Hint.Text = "Поиск недоступен. Повторите попытку или добавьте свою игру."; }
        finally { if (_pending == request) _pending = null; }
    }

    private void Submit(object sender, RoutedEventArgs e)
    {
        if (_api == null)
        {
            if (NameEntered.Length == 0) return;
            Album = _targets.FirstOrDefault(a => a.Title.Equals(NameEntered, StringComparison.OrdinalIgnoreCase));
        }
        DialogResult = true;
    }

    private void SelectOption(object sender, RoutedEventArgs e) => Choose((Choice)((Button)sender).DataContext);
    private async void Choose(Choice choice)
    {
        if (!Query.IsEnabled) return;
        if (choice.Album != null) { Album = choice.Album; DialogResult = true; return; }
        if (_api == null || choice.RemoteId == null) return;
        _pending?.Cancel();
        using var request = new CancellationTokenSource();
        _pending = request;
        Options.IsEnabled = Query.IsEnabled = Custom.IsEnabled = false;
        Hint.Text = "Загружаем обложку…";
        string? path = null;
        try
        {
            path = await Task.Run(() => _api.FirstCoverAsync(choice.RemoteId.Value, request.Token));
        }
        catch (Exception) when (request.IsCancellationRequested) { return; }
        catch (Exception) { /* A missing poster can be added later. */ }
        finally { if (_pending == request) _pending = null; }
        if (request.IsCancellationRequested) return;
        Extra = new ExtraGame(Guid.NewGuid(), choice.Title, path);
        DialogResult = true;
    }

    private void KeyPressed(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Down && Query.IsKeyboardFocused && Options.HasItems)
        {
            Options.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
            e.Handled = true;
        }
        else if (e.Key is Key.Down or Key.Up && Keyboard.FocusedElement is Button { DataContext: Choice } selected)
        {
            selected.MoveFocus(new TraversalRequest(e.Key == Key.Down ? FocusNavigationDirection.Next : FocusNavigationDirection.Previous));
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && Query.IsKeyboardFocused && Options.HasItems)
        {
            e.Handled = true;
            Choose((Choice)Options.Items[0]);
        }
    }
}
