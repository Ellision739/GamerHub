using System.Text.Json;
using CommunityToolkit.Mvvm.Input;

namespace GamerHub.UI.ViewModels;

public record RatingOption(int Number, bool Filled, bool Selected, IRelayCommand Command)
{
    public bool IsMasterpiece => Number == GameCard.Masterpiece;
    public string Label => IsMasterpiece ? "10+" : Number.ToString();
}
public record ReviewRow(string Label, RatingOption[] Options, int? Score);

public partial class MainViewModel
{
    private static readonly (string Key, string Ru, string En)[] Criteria =
    [
        ("gameplay", "Геймплей", "Gameplay"), ("story", "Сюжет", "Story"),
        ("visuals", "Графика", "Graphics"), ("difficulty", "Сложность", "Difficulty"),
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
                var value = scores.GetValueOrDefault(key);
                yield return new ReviewRow(T(ru, en), Enumerable.Range(1, GameCard.Masterpiece).Select(n =>
                    new RatingOption(n, n <= value, n == value, new RelayCommand(() => Try(() =>
                    {
                        if (Selected?.Id != game.Id) return;
                        var next = Scores(Selected);
                        if (next.GetValueOrDefault(key) == n) next.Remove(key);
                        else next[key] = n;
                        var json = JsonSerializer.Serialize(next);
                        _store.UpdateScores(game.Id, json);
                        Selected.Data.ReviewScores = json;
                        OnPropertyChanged(nameof(ReviewRows));
                    })))).ToArray(), value > 0 ? value : null);
            }
        }
    }
}
