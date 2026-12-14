using GamerHub.UI.Services;
using GamerHub.UI.ViewModels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace GamerHub.UI.Views;

public partial class TitleSearch : Window
{
    private readonly SemaphoreSlim _previewSlots = new(3);
    private readonly Dictionary<int, SteamGridDbService.Artwork> _posters = [];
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
            .ThenByDescending(a => a.Title.StartsWith(term, StringComparison.OrdinalIgnoreCase));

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
            if (Options.HasItems) Options.ScrollIntoView(Options.Items[0]);
            Hint.Text = results.Length == 0 ? "Совпадений нет. Можно создать отдельную папку." :
                _create ? "Выберите игру для привязки или введите своё название." : "Выберите папку или игру из списка.";
            Custom.IsEnabled = term.Length > 0;
            return;
        }
        if (term.Length < 3)
        {
            Hint.Text = "";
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
            Options.ItemsSource = results.Select(g => new Choice(g.Name, "SteamGridDB", RemoteId: g.Id)).ToArray();
            Hint.Text = results.Length == 0 ? "Нет совпадений. Попробуйте другое название." : "";
            if (Options.HasItems) Options.ScrollIntoView(Options.Items[0]);
        }
        catch (Exception) when (request.IsCancellationRequested) { }
        catch (Exception) { Hint.Text = _api.Enabled ? "Поиск недоступен. Повторите попытку или добавьте свою игру."
            : "Подключите SteamGridDB в настройках или добавьте свою игру."; }
        finally { if (_pending == request) _pending = null; }
    }

    private void PreviewUnloaded(object sender, RoutedEventArgs e)
    {
        if (sender is Image image && image.Tag is CancellationTokenSource request) request.Cancel();
    }

    private async void PreviewLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not Image { DataContext: Choice choice } image) return;
        image.Source = null;
        using var request = new CancellationTokenSource();
        image.Tag = request;
        var token = request.Token;
        try
        {
            string? path = choice.Album?.Picture;
            if (choice.RemoteId is int id && _api != null)
            {
                await _previewSlots.WaitAsync(token);
                try
                {
                    if (!_posters.TryGetValue(id, out var cover))
                    {
                        cover = (await _api.LoadPageAsync(id, 0, token)).Items.FirstOrDefault();
                        if (cover == null) return;
                        _posters[id] = cover;
                    }
                    path = cover.Thumbnail;
                }
                finally { _previewSlots.Release(); }
            }
            token.ThrowIfCancellationRequested();
            if (string.IsNullOrEmpty(path) || !ReferenceEquals(image.DataContext, choice)) return;
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.DecodePixelWidth = 94;
            bitmap.UriSource = new Uri(path);
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.EndInit();
            image.Source = bitmap;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException) { /* Selecting a result still works offline. */ }
        finally { if (image.Tag == request) image.Tag = null; }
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
            var id = choice.RemoteId.Value;
            path = _posters.TryGetValue(id, out var art)
                ? await Task.Run(() => _api.DownloadAsync(art.Url, request.Token))
                : await Task.Run(() => _api.FirstCoverAsync(id, request.Token));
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
