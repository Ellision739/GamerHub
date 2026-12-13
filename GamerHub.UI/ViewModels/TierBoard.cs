using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GamerHub.UI.Services;
using System.Windows;

namespace GamerHub.UI.ViewModels;

public record TierRow(string Label, string Color, GameCard[] Cards);

public partial class MainViewModel
{
    private TierStore TierFile => new(DataFolder);
    [ObservableProperty] private List<TierList> _lists = [];
    [ObservableProperty] private TierList? _activeList;
    [ObservableProperty] private string _listName = "";
    [ObservableProperty] private string _tierSearch = "";
    [ObservableProperty] private GameCard? _picked;
    public string PickHint => Picked == null ? "Перетащите игру или выберите её и нажмите на букву ряда."
        : $"Выбрано — {Picked.Title}. Нажмите на букву ряда или верните игру в библиотеку.";
    private static readonly (string Name, string Color)[] Ranks =
        [("S", "#FF868E"), ("A", "#FFB576"), ("B", "#F8D56A"), ("C", "#84DAB4"), ("D", "#85BDF9"), ("F", "#BD9AF8")];
    public IEnumerable<TierRow> Rows => Ranks.Select(rank => new TierRow(rank.Name, rank.Color,
        Games.Where(g => ActiveList?.Ranks.GetValueOrDefault(g.Id) == rank.Name).ToArray()));
    public IEnumerable<GameCard> Unranked => Games.Where(g => ActiveList?.Ranks.ContainsKey(g.Id) == false &&
        g.Title.Contains(TierSearch.Trim(), StringComparison.CurrentCultureIgnoreCase));

    partial void OnPickedChanged(GameCard? value) => OnPropertyChanged(nameof(PickHint));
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
    [RelayCommand] private void Assign(string label) => Try(() =>
    {
        if (Picked == null || ActiveList == null || !Games.Any(g => g.Id == Picked.Id)) return;
        var old = ActiveList.Ranks;
        var changed = new Dictionary<Guid, string>(old);
        if (label == "-") changed.Remove(Picked.Id);
        else if (Ranks.Any(r => r.Name == label)) changed[Picked.Id] = label;
        else return;
        ActiveList.Ranks = changed;
        try { TierFile.Save(Lists); }
        catch { ActiveList.Ranks = old; throw; }
        Picked = null;
        RefreshBoard();
    });
}
