using System.Text.Json;
using CommunityToolkit.Mvvm.Input;

namespace GamerHub.UI.ViewModels;

public record RatingOption(int Number, bool Filled, bool Selected, IRelayCommand Command)
{
    public bool IsMasterpiece => Number == GameCard.Masterpiece;
    public string Label => IsMasterpiece ? "10+" : Number.ToString();
}
public record ReviewRow(string Label, RatingOption[] Options, int? Score, IRelayCommand ToggleNotApplicable)
{
    // An absent score is still undecided. Zero is an explicit choice outside the rating scale.
    public bool NotApplicable => Score == 0;
}

public partial class MainViewModel
{
    private static readonly (string Key, string Ru, string En)[] Criteria =
    [
        ("gameplay", "Геймплей", "Gameplay"), ("story", "Сюжет", "Story"),
        ("visuals", "Графика", "Graphics"), ("difficulty", "Баланс сложности", "Difficulty balance"),
        ("sound", "Звук и музыка", "Sound & music"), ("atmosphere", "Атмосфера", "Atmosphere"),
        ("performance", "Оптимизация и баги", "Performance & bugs"), ("direction", "Режиссура", "Direction")
    ];

    private static Dictionary<string, int> Scores(GameCard game) =>
        JsonSerializer.Deserialize<Dictionary<string, int>>(game.Data.ReviewScores ?? "{}") ?? [];

    public IEnumerable<ReviewRow> ReviewRows
    {
        get
        {
            if (Selected is not { } game) yield break;
            var scores = Scores(game);
            foreach (var (key, ru, en) in Criteria)
            {
                int? value = scores.TryGetValue(key, out var saved) ? saved : null;
                var options = Enumerable.Range(1, GameCard.Masterpiece).Select(n =>
                    new RatingOption(n, n <= value, n == value, ScoreCommand(game.Id, key, n)));
                yield return new ReviewRow(T(ru, en), options.ToArray(), value, ScoreCommand(game.Id, key, 0));
            }
        }
    }

    private IRelayCommand ScoreCommand(Guid id, string key, int value) => new RelayCommand(() => Try(() =>
    {
        if (Selected?.Id != id) return;
        var next = Scores(Selected);
        if (next.TryGetValue(key, out var current) && current == value) next.Remove(key);
        else next[key] = value;
        var json = JsonSerializer.Serialize(next);
        _store.UpdateScores(id, json);
        Selected.Data.ReviewScores = json;
        OnPropertyChanged(nameof(ReviewRows));
    }));
}
