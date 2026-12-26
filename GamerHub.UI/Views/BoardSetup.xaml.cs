using CommunityToolkit.Mvvm.ComponentModel;
using GamerHub.UI.Services;
using GamerHub.UI.ViewModels;
using Microsoft.Win32;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

namespace GamerHub.UI.Views;

public partial class BoardSetup : Window
{
    private sealed class Entry(Guid id, string title, string? image, bool selected, bool custom = false, bool imported = false) : ObservableObject
    {
        public Guid Id { get; } = id;
        public string Title { get; set; } = title;
        public string? Image { get; private set; } = image;
        public void SetImportedImage(string path) { Image = path; Imported = false; }
        public string[] Genres { get; init; } = [];
        public bool Custom { get; } = custom;
        public bool Imported { get; private set; } = imported;
        private bool _included = selected;
        public bool Included { get => _included; set => SetProperty(ref _included, value); }
    }

    private readonly List<Entry> _entries = [];
    private readonly List<TierList> _lists;
    private readonly TierList _original;
    private readonly string _root;
    private string? _cover;
    private readonly List<string> _pendingFiles = [];
    public TierList? Result { get; private set; }

    public BoardSetup(GameCard[] games, List<TierList> lists, TierList? current, string root)
    {
        InitializeComponent();
        Owner = System.Windows.Application.Current.MainWindow;
        MaxHeight = SystemParameters.WorkArea.Height * .94;
        Closed += (_, _) =>
        {
            if (Result != null) return;
            foreach (var path in _pendingFiles)
                try { File.Delete(path); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        };
        Title = current == null ? T("Новый тир-лист", "New tier list") : T("Игры и оформление", "Games and layout");
        Confirm.Content = current == null ? T("Создать", "Create") : T("Сохранить", "Save");
        _root = root;
        _lists = lists;
        _original = current ?? new TierList();
        BoardName.Text = _original.Name;
        Shape.ItemsSource = new[] { "2:3", "1:1", "16:9" };
        Shape.SelectedItem = _original.Shape;
        Labels.IsChecked = _original.ShowTitles;
        if (File.Exists(current?.CoverPath)) ShowCover(current.CoverPath);
        foreach (var item in _original.Extras)
            Add(new Entry(item.Id, item.Title, item.CoverPath, true, true));
        foreach (var game in games.OrderBy(g => g.Title))
            Add(new Entry(game.Id, game.Title, game.Cover, current != null && current.LibraryIds?.Contains(game.Id) != false)
            {
                Genres = SteamGenres.Split(game.Data.Genre).Select(SteamGenres.Display).ToArray()
            });
        GenreFilter.ItemsSource = SteamGenres.FilterOptions(_entries.SelectMany(e => e.Genres));
        GenreFilter.SelectedIndex = 0;
        RefreshEntries();
        Loaded += (_, _) => { BoardName.Focus(); BoardName.SelectAll(); };
    }

    private void Add(Entry entry)
    {
        entry.PropertyChanged += (_, _) => { if (!_selecting) UpdateCount(); };
        _entries.Add(entry);
    }

    private Entry[] _visible = [];
    private bool _selecting;
    private void ChangeGenre(object sender, SelectionChangedEventArgs e) { if (IsLoaded) RefreshEntries(); }

    private void RefreshEntries()
    {
        var query = Search.Text.Trim();
        _visible = _entries.Where(e => e.Title.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                && (GenreFilter.SelectedIndex switch
                {
                    0 => true,
                    1 => e.Genres.Length == 0,
                    _ => e.Genres.Contains((string)GenreFilter.SelectedItem, StringComparer.OrdinalIgnoreCase)
                }))
            .OrderByDescending(e => e.Imported).ToArray();
        Choices.Source = _visible;
        UpdateCount();
    }

    private void UpdateCount()
    {
        var count = _entries.Count(e => e.Included);
        ToggleSelection.IsEnabled = _visible.Length > 0;
        ToggleSelection.SetResourceReference(ContentControl.ContentProperty,
            _visible.Length > 0 && _visible.All(e => e.Included) ? "UiBoardNone" : "UiBoardAll");
        Feedback.Text = _visible.Length > 0 ? T($"Найдено · {_visible.Length}    Выбрано игр · {count}", $"Matches · {_visible.Length}    Selected · {count}")
            : T("Нет совпадений. Можно добавить свои изображения.", "No matches. You can add your own images.");
    }

    private void Filter(object sender, TextChangedEventArgs e) { if (IsLoaded) RefreshEntries(); }
    private void ToggleAll(object sender, RoutedEventArgs e)
    {
        var include = _visible.Any(item => !item.Included);
        _selecting = true;
        try { foreach (var item in _visible) item.Included = include; }
        finally { _selecting = false; UpdateCount(); }
    }

    private static BitmapImage ReadImage(string path)
    {
        using var stream = File.OpenRead(path);
        var image = new BitmapImage();
        var meta = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0];
        if ((long)meta.PixelWidth * meta.PixelHeight > 100_000_000)
            throw new InvalidDataException(T("Изображение больше 100 мегапикселей.", "Image exceeds 100 megapixels."));
        var width = Math.Max(1, (int)(meta.PixelWidth * Math.Min(1, 1200d / Math.Max(meta.PixelWidth, meta.PixelHeight))));
        stream.Position = 0;
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = stream;
        image.DecodePixelWidth = width;
        image.EndInit();
        image.Freeze();
        return image;
    }

    private void ShowCover(string path)
    {
        try
        {
            Preview.Source = ReadImage(path);
            Plus.Visibility = Visibility.Collapsed;
            _cover = path;
        }
        catch (Exception) { Feedback.Text = T("Не удалось открыть обложку.", "Unable to load the cover."); }
    }

    private void Cover(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFileDialog { Filter = Dialogs.Images };
        if (picker.ShowDialog(this) == true) ShowCover(picker.FileName);
    }

    private void AddFiles(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFileDialog { Filter = Dialogs.Images, Multiselect = true };
        if (picker.ShowDialog(this) != true) return;
        Search.Clear();
        GenreFilter.SelectedIndex = 0;
        foreach (var path in picker.FileNames)
        {
            if (_entries.Any(e => string.Equals(e.Image, path, StringComparison.OrdinalIgnoreCase))) continue;
            Add(new Entry(Guid.NewGuid(), Path.GetFileNameWithoutExtension(path), path, true, true, true));
        }
        RefreshEntries();
    }

    private void Submit(object sender, RoutedEventArgs e)
    {
        var name = BoardName.Text.Trim();
        if (name.Length == 0 || _lists.Any(l => l.Id != _original.Id && l.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
        {
            Feedback.Text = T("Укажи уникальное название тир-листа.", "Enter a unique tier list name.");
            BoardName.Focus();
            return;
        }
        var selected = _entries.Where(e => e.Included).ToArray();
        if (selected.Any(e => string.IsNullOrWhiteSpace(e.Title)))
        {
            Feedback.Text = T("Введи название для каждого изображения.", "Give every image a title.");
            return;
        }
        var excluded = _entries.Where(e => !e.Included).Select(e => e.Id).ToHashSet();
        if (excluded.Any(_original.Ranks.ContainsKey) && !Dialogs.ConfirmRemoval(
            T("Убрать отмеченные ранее игры из тиров этого списка?", "Remove the deselected games from their tiers?"))) return;
        try
        {
            var ids = selected.Where(e => !e.Custom).Select(e => e.Id).ToHashSet();
            // Keep hidden library entries when changing display options.
            if (_original.LibraryIds != null) ids.UnionWith(_original.LibraryIds.Except(excluded));
            var extras = new List<ExtraGame>();
            foreach (var entry in selected.Where(e => e.Custom))
            {
                if (entry.Imported)
                {
                    var image = PosterImage.Save(ReadImage(entry.Image!), _root);
                    _pendingFiles.Add(image);
                    entry.SetImportedImage(image);
                }
                extras.Add(new ExtraGame(entry.Id, entry.Title.Trim(), entry.Image));
            }
            Result = _original with
            {
                Name = name, ShowTitles = Labels.IsChecked == true, Shape = (string?)Shape.SelectedItem ?? "2:3",
                CoverPath = _cover != null && _cover != _original.CoverPath ? PosterImage.Save(ReadImage(_cover), _root) : _original.CoverPath,
                LibraryIds = ids, Extras = extras, Order = _original.Order.Except(excluded).ToList(),
                Ranks = _original.Ranks.Where(r => !excluded.Contains(r.Key)).ToDictionary()
            };
            DialogResult = true;
        }
        catch (Exception ex) { Feedback.Text = ex.GetBaseException().Message; }
    }
}
