using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GamerHub.UI.Services;
using GamerHub.UI.Views;
using GamerHub.Domain.Entities;
using System.Windows;

namespace GamerHub.UI.ViewModels;

public record TierRow(TierBand Band, GameCard[] Cards)
{
    public string Ink
    {
        get
        {
            var c = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(Band.Color);
            return .2126 * c.ScR + .7152 * c.ScG + .0722 * c.ScB > .2 ? "#120F1E" : "White";
        }
    }
}

public record BoardPreview(TierList List, GameCard[] Posters, int Count)
{
    public string Summary => (Locale.English ? $"Games ranked · {Count}" : $"Оценено игр · {Count}");
    public override string ToString() => List.Name;
}

public partial class MainViewModel
{
    private TierStore TierFile => new(DataFolder);
    [ObservableProperty] private List<TierList> _lists = [];
    [ObservableProperty] private TierList? _activeList;
    [ObservableProperty] private string _boardSearch = "";
    partial void OnBoardSearchChanged(string value)
    {
        OnPropertyChanged(nameof(Boards));
        OnPropertyChanged(nameof(BoardEmpty));
    }
    public string BoardEmpty => string.IsNullOrWhiteSpace(BoardSearch)
        ? T("Создайте первый тир-лист и выберите игры.", "Create your first tier list and choose your games.")
        : T("Нет списков с таким названием.", "No matching tier lists.");
    [ObservableProperty] private string _tierSearch = "";
    [ObservableProperty] private GameCard? _picked;
    public IEnumerable<BoardPreview> Boards => Lists.Where(list => list.Name.Contains(BoardSearch.Trim(), StringComparison.CurrentCultureIgnoreCase)).Select(list =>
    {
        var groups = OrderedGames(list, false).ToLookup(g => list.Ranks.GetValueOrDefault(g.Id));
        var ranked = list.Bands.SelectMany(b => groups[b.Key]).ToArray();
        return new BoardPreview(list, ranked.Take(4).Select(g => WithTile(list, g)).ToArray(), ranked.Length);
    });

    [RelayCommand] private void OpenBoard(TierList? list) => ActiveList = list;
    [RelayCommand] private void ExportBoard() => Try(() =>
    {
        if (ActiveList is not { } list) return;
        var safe = string.Join("_", list.Name.Split(System.IO.Path.GetInvalidFileNameChars())).TrimEnd('.', ' ');
        var picker = new Microsoft.Win32.SaveFileDialog
        {
            Title = T("Сохранить тир-лист как картинку", "Save tier list as an image"), FileName = safe,
            Filter = "PNG|*.png|JPEG|*.jpg;*.jpeg", DefaultExt = ".png", AddExtension = true
        };
        if (picker.ShowDialog(System.Windows.Application.Current.MainWindow) == true)
            TierPoster.Save(picker.FileName, Rows.ToArray(), list);
    });

    partial void OnListsChanged(List<TierList> value) => OnPropertyChanged(nameof(Boards));
    public string PickHint => Picked == null ? T("Перетащите игру в нужный тир или верните в «Без тира».", "Drag a game into a tier or back to Unranked.")
        : (Locale.English ? $"Selected — {Picked.Title}. Click a tier name." : $"Выбрано — {Picked.Title}. Нажмите на название тира.");
    public bool ExtraSelected => ActiveList?.Extras.Any(e => e.Id == Picked?.Id) == true;
    private IEnumerable<GameCard> BoardGames => GamesFor(ActiveList);
    private IEnumerable<GameCard> GamesFor(TierList? list) => Games.Where(g => list?.LibraryIds?.Contains(g.Id) != false).Concat((list?.Extras ?? []).Select(e =>
        new GameCard(new Game { Id = e.Id, Title = e.Title, CoverImagePath = e.CoverPath })));
    private static GameCard WithTile(TierList list, GameCard game) =>
        list.Sheet?.GetTile(game.Id) is { } tile ? game with { BoardTile = tile } : game;

    private IEnumerable<GameCard> OrderedGames(TierList? list, bool loadTiles = true)
    {
        if (list == null) return [];
        var remaining = GamesFor(list).ToDictionary(g => g.Id,
            g => loadTiles ? WithTile(list, g) : g);
        var ordered = new List<GameCard>();
        foreach (var id in list.Order)
            if (remaining.Remove(id, out var card)) ordered.Add(card);
        return ordered.Concat(remaining.Values);
    }
    private IEnumerable<TierRow> RowsFor(TierList list)
    {
        var groups = OrderedGames(list).ToLookup(g => list.Ranks.GetValueOrDefault(g.Id));
        return list.Bands.Select(b => new TierRow(b, groups[b.Key].ToArray()));
    }
    public IEnumerable<TierRow> Rows => ActiveList is { } list ? RowsFor(list) : [];
    public IEnumerable<GameCard> Unranked => OrderedGames(ActiveList).Where(g => ActiveList?.Ranks.ContainsKey(g.Id) == false &&
        g.Title.Contains(TierSearch.Trim(), StringComparison.CurrentCultureIgnoreCase));

    partial void OnPickedChanged(GameCard? value)
    {
        OnPropertyChanged(nameof(PickHint));
        OnPropertyChanged(nameof(ExtraSelected));
    }
    public bool PoolEmpty => !Unranked.Any();
    partial void OnTierSearchChanged(string value)
    {
        OnPropertyChanged(nameof(Unranked));
        OnPropertyChanged(nameof(PoolEmpty));
    }
    partial void OnActiveListChanged(TierList? value)
    {
        Picked = null;
        TierSearch = "";
        RefreshBoard();
    }
    public string? BoardImage => System.IO.File.Exists(ActiveList?.CoverPath) ? ActiveList.CoverPath : null;
    public string BoardImageAction => BoardImage == null ? T("Загрузить обложку", "Upload cover") : T("Сменить обложку", "Change cover");
    private void RefreshBoard()
    {
        OnPropertyChanged(nameof(BoardImage));
        OnPropertyChanged(nameof(BoardImageAction));
        if (ActiveList == null) OnPropertyChanged(nameof(Boards));
        OnPropertyChanged(nameof(Rows));
        OnPropertyChanged(nameof(PoolEmpty));
        OnPropertyChanged(nameof(Unranked));
    }

    [RelayCommand]
    private void ConfigureBoard() => Try(() =>
    {
        var current = ActiveList;
        var dialog = new BoardSetup(Games, Lists, current, DataFolder);
        if (dialog.ShowDialog() != true || dialog.Result is not { } result) return;
        if (current == null) CreateList(result);
        else
        {
            var next = Lists.Select(item => item.Id == result.Id ? result : item).ToList();
            TierFile.Save(next);
            Lists = next;
            ActiveList = result;
        }
    });

    public void CreateList(TierList list)
    {
        if (string.IsNullOrWhiteSpace(list.Name) || Lists.Any(l => l.Name.Equals(list.Name, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException(T("Введите другое название списка.", "Choose another list name."));
        List<TierList> updated = [.. Lists, list];
        TierFile.Save(updated);
        Lists = updated;
        ActiveList = list;
        BoardSearch = "";
    }

    [RelayCommand]
    private void RemoveList() => Try(() =>
    {
        if (ActiveList is not { } list || !Dialogs.ConfirmRemoval((Locale.English ? $"Delete tier list “{list.Name}”?" : $"Удалить тир-лист «{list.Name}»?"))) return;
        var updated = Lists.Where(l => l != list).ToList();
        TierFile.Save(updated);
        Lists = updated;
        ActiveList = null;
    });

    [RelayCommand] private void Pick(GameCard card) => Picked = Picked?.Id == card.Id ? null : card;
    [RelayCommand] private void Assign(string key)
    {
        if (Picked != null) MoveCard(Picked, key, int.MaxValue);
    }

    public void MoveCard(GameCard card, string key, int slot) => Try(() =>
    {
        if (ActiveList is not { } list || !BoardGames.Any(g => g.Id == card.Id)) return;
        var row = key == "-" ? Unranked : Rows.FirstOrDefault(r => r.Band.Key == key)?.Cards;
        if (row == null) return;
        CommitBoard(list.Place(card.Id, key, row.Select(g => g.Id).ToArray(), slot));
        Picked = null;
        if (key == "-") TierSearch = "";
    });

    private void CommitBoard(TierList updated)
    {
        var list = Lists.Single(l => l.Id == updated.Id);
        TierFile.Save(Lists.Select(l => l == list ? updated : l).ToList());
        list.Ranks = updated.Ranks;
        list.Order = updated.Order;
        list.Bands = updated.Bands;
        list.Extras = updated.Extras;
        list.CoverPath = updated.CoverPath;
        RefreshBoard();
    }

    [RelayCommand] private void BoardCover() => Try(() =>
    {
        if (ActiveList is not { } list) return;
        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = Dialogs.Images };
        if (dialog.ShowDialog() != true) return;
        var image = new System.Windows.Media.Imaging.BitmapImage();
        image.BeginInit();
        image.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
        image.DecodePixelWidth = 1000;
        image.UriSource = new Uri(dialog.FileName);
        image.EndInit();
        CommitBoard(list with { CoverPath = PosterImage.Save(image, DataFolder) });
    });

    [RelayCommand] private void EditBand(TierBand? band)
    {
        if (ActiveList is not { } list) return;
        Dialogs.EditBand(band, result =>
        {
            var bands = list.Bands.ToList();
            if (band == null) bands.Add(result);
            else bands[bands.IndexOf(band)] = result;
            CommitBoard(list with { Bands = bands });
        });
    }

    [RelayCommand] private void RemoveBand(TierBand band) => Try(() =>
    {
        if (ActiveList is not { } list || !Dialogs.ConfirmRemoval((Locale.English ? $"Delete tier “{band.Name}”? Its games will return to Unranked." : $"Удалить тир «{band.Name}»? Игры вернутся в раздел «Без тира»."))) return;
        CommitBoard(list.WithoutBand(band.Key));
    });

    [RelayCommand] private void RaiseBand(TierBand band) => MoveBand(band, -1);
    [RelayCommand] private void LowerBand(TierBand band) => MoveBand(band, 1);
    private void MoveBand(TierBand band, int delta) => Try(() =>
    {
        if (ActiveList is not { } list) return;
        var bands = list.Bands.ToList();
        var i = bands.IndexOf(band);
        if (i < 0 || i + delta < 0 || i + delta >= bands.Count) return;
        (bands[i], bands[i + delta]) = (bands[i + delta], bands[i]);
        CommitBoard(list with { Bands = bands });
    });

    [RelayCommand] private void RenameList()
    {
        if (ActiveList is not { } list) return;
        Dialogs.RenameList(list.Name, name =>
        {
            if (name.Length == 0 || Lists.Any(l => l.Id != list.Id && l.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException(T("Введите другое название списка.", "Choose another list name."));
            var renamed = list with { Name = name };
            var updated = Lists.Select(l => l.Id == list.Id ? renamed : l).ToList();
            TierFile.Save(updated);
            Lists = updated;
            ActiveList = renamed;
        });
    }

    [RelayCommand] private void EditExtra()
    {
        if (ActiveList is not { } list || list.Extras.Find(e => e.Id == Picked?.Id) is not { } game) return;
        Dialogs.EditExtra(_covers, DataFolder, game, extra =>
        {
            CommitBoard(list with { Extras = list.Extras.Select(e => e.Id == extra.Id ? extra : e).ToList() });
            Picked = BoardGames.Single(g => g.Id == extra.Id);
        });
    }

    [RelayCommand] private void AddExtra()
    {
        if (ActiveList is not { } list) return;
        Try(() => Dialogs.EditExtra(_covers, DataFolder, null, extra =>
        {
            CommitBoard(list with { Extras = [extra, .. list.Extras], Order = [extra.Id, .. list.Order] });
            TierSearch = "";
            Picked = BoardGames.Single(g => g.Id == extra.Id);
        }));
    }

    [RelayCommand] private void RemoveExtra() => Try(() =>
    {
        if (!ExtraSelected || ActiveList is not { } list || Picked is not { } game ||
            !Dialogs.ConfirmRemoval((Locale.English ? $"Remove “{game.Title}” from this list?" : $"Убрать «{game.Title}» из этого списка?"))) return;
        var ranks = new Dictionary<Guid, string>(list.Ranks);
        ranks.Remove(game.Id);
        CommitBoard(list with { Extras = list.Extras.Where(e => e.Id != game.Id).ToList(), Ranks = ranks, Order = list.Order.Where(id => id != game.Id).ToList() });
        Picked = null;
    });
}
