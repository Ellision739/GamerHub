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
    private static Dictionary<string, int> Scores(GameCard game) =>
        JsonSerializer.Deserialize<Dictionary<string, int>>(game.Data.ReviewScores ?? "{}") ?? [];

    public IEnumerable<ReviewRow> ReviewRows
    {
        get
        {
            if (Selected is not { } game) yield break;
            var scores = Scores(game);
            foreach (var key in VisibleKeys(scores))
            {
                var (_, ru, en) = Criteria.Single(c => c.Key == key);
                int? value = scores.TryGetValue(key, out var saved) ? saved : null;
                var options = Enumerable.Range(1, GameCard.Masterpiece).Select(n =>
                    new RatingOption(n, n <= value, n == value, ScoreCommand(game.Id, key, n)));
                yield return new ReviewRow(T(ru, en), options.ToArray(), value, ScoreCommand(game.Id, key, 0));
            }
        }
    }

    private IRelayCommand ScoreCommand(Guid id, string key, int value, string property = nameof(ReviewRows)) =>
        new RelayCommand(() => Try(() => SetScore(id, key, value, property)));

    private void SetScore(Guid id, string key, int value, string property)
    {
        if (Selected?.Id != id) return;
        var next = Scores(Selected);
        if (next.TryGetValue(key, out var current) && current == value) next.Remove(key);
        else next[key] = value;
        SaveScores(Selected, next);
        OnPropertyChanged(property);
    }

    private void SaveScores(GameCard game, Dictionary<string, int> scores)
    {
        var json = JsonSerializer.Serialize(scores);
        _store.UpdateScores(game.Id, json);
        game.Data.ReviewScores = json;
    }
}
