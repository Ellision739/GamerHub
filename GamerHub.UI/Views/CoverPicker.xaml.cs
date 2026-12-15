using GamerHub.UI.Services;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace GamerHub.UI.Views;

public partial class CoverPicker : Window
{
    private readonly SteamGridDbService _api;
    private CancellationTokenSource? _request;
    private int _page;
    private int _count;
    public string? SelectedUrl { get; private set; }
    public string? LocalPath { get; private set; }

    public CoverPicker(Window owner, SteamGridDbService api, string title)
    {
        InitializeComponent();
        Owner = owner;
        MaxHeight = SystemParameters.WorkArea.Height * .94;
        MaxWidth = SystemParameters.WorkArea.Width * .94;
        _api = api;
        Query.Text = title;
        Loaded += async (_, _) => await SearchAsync();
        Closed += (_, _) => _request?.Cancel();
    }

    private async Task Run(string status, Func<CancellationToken, Task> action)
    {
        _request?.Cancel();
        var request = new CancellationTokenSource();
        _request = request;
        Message.Text = status;
        Previous.IsEnabled = Next.IsEnabled = Apply.IsEnabled = false;
        try { await action(request.Token); }
        catch (Exception) when (request.IsCancellationRequested) { }
        catch (Exception ex)
        {
            Message.Text = ex is OperationCanceledException ? T("Сервис не ответил вовремя. Повторите поиск.", "The service timed out. Try again.") : ex.Message;
        }
        finally
        {
            if (_request == request)
            {
                _request = null;
                Previous.IsEnabled = _page > 0;
                Next.IsEnabled = _page + 1 < _count;
                Apply.IsEnabled = Choices.SelectedItem != null;
            }
            request.Dispose();
        }
    }

    private async void Search(object sender, RoutedEventArgs e) => await SearchAsync();
    private async void SearchOnEnter(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { e.Handled = true; await SearchAsync(); }
    }

    private async Task SearchAsync()
    {
        if (string.IsNullOrWhiteSpace(Query.Text)) return;
        _count = _page = 0;
        Choices.ItemsSource = Matches.ItemsSource = null;
        Pages.Text = "";
        await Run(T("Ищем игру…", "Finding game…"), async token =>
        {
            var results = await _api.SearchAsync(Query.Text, token);
            token.ThrowIfCancellationRequested();
            Matches.ItemsSource = results;
            if (results.Length == 0) Message.Text = T("Нет совпадений. Попробуйте другое название.", "No matches. Try another title.");
        });
        if (Matches.Items.Count > 0 && Matches.SelectedIndex < 0) Matches.SelectedIndex = 0;
    }

    private async void ChooseGame(object sender, SelectionChangedEventArgs e)
    {
        if (Matches.SelectedItem != null)
        {
            _count = _page = 0;
            Choices.ItemsSource = null;
            Pages.Text = "";
            await LoadPage(0);
        }
    }

    private async void PreviousPage(object sender, RoutedEventArgs e) => await LoadPage(_page - 1);
    private async void NextPage(object sender, RoutedEventArgs e) => await LoadPage(_page + 1);
    private async Task LoadPage(int page)
    {
        if (Matches.SelectedItem is not SteamGridDbService.Result game) return;
        await Run(T("Загружаем варианты…", "Loading covers…"), async token =>
        {
            var result = await _api.LoadPageAsync(game.Id, page, token);
            token.ThrowIfCancellationRequested();
            _page = page;
            _count = result.PageCount;
            Choices.ItemsSource = result.Items;
            Message.Text = result.Total > 0 ? (Locale.English ? $"Available covers — {result.Total}" : $"Доступно обложек — {result.Total}") : T("У этой игры нет вертикальных обложек.", "No vertical covers for this game.");
            Pages.Text = $"{page + 1} / {_count}";
            if (result.Items.Length > 0) Choices.ScrollIntoView(result.Items[0]);
        });
    }

    private void PreviewFailed(object sender, ExceptionRoutedEventArgs e)
    {
        if (sender is Image image && image.DataContext is SteamGridDbService.Artwork item && image.Tag == null)
        {
            image.Tag = true;
            image.Source = new BitmapImage(new Uri(item.Url));
        }
    }

    private void ChooseImage(object sender, SelectionChangedEventArgs e) =>
        Apply.IsEnabled = _request == null && Choices.SelectedItem != null;

    private async void Save(object sender, RoutedEventArgs e)
    {
        if (Choices.SelectedItem is not SteamGridDbService.Artwork item) return;
        await Run(T("Сохраняем обложку…", "Saving cover…"), async token =>
        {
            Choices.IsHitTestVisible = false;
            try { LocalPath = await Task.Run(() => _api.DownloadAsync(item.Url, token), token); }
            finally { Choices.IsHitTestVisible = true; }
            token.ThrowIfCancellationRequested();
            SelectedUrl = item.Url;
            DialogResult = true;
        });
    }
}
