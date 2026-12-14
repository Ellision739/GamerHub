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

public partial class MainViewModel
{
    private TierStore TierFile => new(DataFolder);
    [ObservableProperty] private List<TierList> _lists = [];
    [ObservableProperty] private TierList? _activeList;
    [ObservableProperty] private string _listName = "";
    [ObservableProperty] private string _tierSearch = "";
    [ObservableProperty] private GameCard? _picked;
    public string PickHint => Picked == null ? "Перетащите игру в тир или выберите её и нажмите на название тира."
        : $"Выбрано — {Picked.Title}. Нажмите на название тира.";
    public bool ExtraSelected => ActiveList?.Extras.Any(e => e.Id == Picked?.Id) == true;
    private IEnumerable<GameCard> BoardGames => Games.Concat((ActiveList?.Extras ?? []).Select(e =>
        new GameCard(new Game { Id = e.Id, Title = e.Title, CoverImagePath = e.CoverPath })));
    public IEnumerable<TierRow> Rows => (ActiveList?.Bands ?? []).Select(b => new TierRow(b,
        BoardGames.Where(g => ActiveList!.Ranks.GetValueOrDefault(g.Id) == b.Key).ToArray()));
    public IEnumerable<GameCard> Unranked => BoardGames.Where(g => ActiveList?.Ranks.ContainsKey(g.Id) == false &&
        g.Title.Contains(TierSearch.Trim(), StringComparison.CurrentCultureIgnoreCase));

    partial void OnPickedChanged(GameCard? value)
    {
        OnPropertyChanged(nameof(PickHint));
        OnPropertyChanged(nameof(ExtraSelected));
    }
    partial void OnTierSearchChanged(string value) => OnPropertyChanged(nameof(Unranked));
    partial void OnActiveListChanged(TierList? value)
    {
        Picked = null;
        TierSearch = "";
        RefreshBoard();
    }
    private void RefreshBoard()
    {
        OnPropertyChanged(nameof(Rows));
        OnPropertyChanged(nameof(Unranked));
    }

    [RelayCommand]
    private void CreateList() => Try(() =>
    {
        var name = ListName.Trim();
        if (name.Length == 0) name = $"Тир-лист {Lists.Count + 1}";
        if (Lists.Any(l => string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Введите другое название списка.");
        var list = new TierList { Name = name };
        List<TierList> updated = [.. Lists, list];
        TierFile.Save(updated);
        Lists = updated;
        ActiveList = list;
        ListName = "";
    });

    [RelayCommand]
    private void RemoveList() => Try(() =>
    {
        if (ActiveList is not { } list || MessageBox.Show($"Удалить тир-лист «{list.Name}»?", "GameJournal",
            MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        var updated = Lists.Where(l => l != list).ToList();
        TierFile.Save(updated);
        Lists = updated;
        ActiveList = updated.FirstOrDefault();
    });

    [RelayCommand] private void Pick(GameCard card) => Picked = Picked?.Id == card.Id ? null : card;
    [RelayCommand] private void Assign(string key) => Try(() =>
    {
        if (Picked == null || ActiveList is not { } list || !BoardGames.Any(g => g.Id == Picked.Id)) return;
        var ranks = new Dictionary<Guid, string>(list.Ranks);
        if (key == "-") ranks.Remove(Picked.Id);
        else if (list.Bands.Any(b => b.Key == key)) ranks[Picked.Id] = key;
        else return;
        CommitBoard(list with { Ranks = ranks });
        Picked = null;
    });

    private void CommitBoard(TierList updated)
    {
        var list = Lists.Single(l => l.Id == updated.Id);
        TierFile.Save(Lists.Select(l => l == list ? updated : l).ToList());
        list.Ranks = updated.Ranks;
        list.Bands = updated.Bands;
        list.Extras = updated.Extras;
        RefreshBoard();
    }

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
        if (ActiveList is not { } list || MessageBox.Show($"Удалить тир «{band.Name}»? Игры вернутся в раздел «Без тира».",
            "GameJournal", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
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
                throw new InvalidOperationException("Введите другое название списка.");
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
        Dialogs.EditExtra(_covers, game, extra =>
        {
            CommitBoard(list with { Extras = list.Extras.Select(e => e.Id == extra.Id ? extra : e).ToList() });
            Picked = BoardGames.Single(g => g.Id == extra.Id);
        });
    }

    [RelayCommand] private void AddExtra()
    {
        if (ActiveList is not { } list) return;
        Dialogs.EditExtra(_covers, null, extra =>
        {
            CommitBoard(list with { Extras = [extra, .. list.Extras] });
            TierSearch = "";
            Picked = BoardGames.Single(g => g.Id == extra.Id);
        });
    }

    [RelayCommand] private void RemoveExtra() => Try(() =>
    {
        if (!ExtraSelected || ActiveList is not { } list || Picked is not { } game ||
            MessageBox.Show($"Убрать «{game.Title}» из этого списка?", "GameJournal", MessageBoxButton.YesNo,
                MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        var ranks = new Dictionary<Guid, string>(list.Ranks);
        ranks.Remove(game.Id);
        CommitBoard(list with { Extras = list.Extras.Where(e => e.Id != game.Id).ToList(), Ranks = ranks });
        Picked = null;
    });
}
