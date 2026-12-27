using System.Text.Json;
using CommunityToolkit.Mvvm.Input;

namespace GamerHub.UI.ViewModels;

public record ReviewMetric(string Label, int Count, double Mean, IRelayCommand ShowGames)
{
    public string Value => Mean.ToString("0.0", Locale.Culture);
    public string Hint => T("Оценок", "Ratings") + $" · {Count}   /   " + T("Открыть в библиотеке", "Open in library");
    public System.Windows.GridLength Filled => new(Mean, System.Windows.GridUnitType.Star);
    public System.Windows.GridLength Remaining => new(10 - Mean, System.Windows.GridUnitType.Star);
}

public sealed partial record GameCard
{
    // Review JSON is read only when needed. A score edit replaces it without reloading the library.
    private string? _parsedJson;
    private Dictionary<string, int>? _ratings;

    internal IReadOnlyDictionary<string, int> Ratings
    {
        get
        {
            if (_ratings != null && _parsedJson == Data.ReviewScores) return _ratings;
            var parsed = JsonSerializer.Deserialize<Dictionary<string, int>>(Data.ReviewScores ?? "{}");
            _parsedJson = Data.ReviewScores;
            return _ratings = parsed ?? [];
        }
    }

    public int? RatingFor(string key) =>
        Ratings.TryGetValue(key, out int value) && value is >= 1 and <= Masterpiece ? value : null;

    public double? ReviewAverage => MainViewModel.Criteria
        .Select(c => RatingFor(c.Key) is int n ? Math.Min(n, 10) : (double?)null).Average()
        ?? (Data.Score is > 0 and <= Masterpiece ? Math.Min(10d, Data.Score.Value) : null);

    public string SortBadge { get; private set; } = "";

    internal void UpdateBadge(string? key, bool average)
    {
        var label = key != null ? RatingFor(key) switch
        {
            Masterpiece => "10+",
            int n => n.ToString(),
            _ => null
        } : average ? ReviewAverage?.ToString("0.0", Locale.Culture) : null;
        var badge = label == null ? "" : "★  " + label;
        if (badge == SortBadge) return;
        SortBadge = badge;
        PropertyChanged?.Invoke(this, new(nameof(SortBadge)));
    }
}

public partial class MainViewModel
{
    private static string CriterionOrder(string ru, string en) => "★  " + T(ru, en);
    private string? OrderedCriterion => Criteria.FirstOrDefault(c => CriterionOrder(c.Ru, c.En) == Order).Key;
    private bool ByAverage => Order == T("По оценке", "Rating");

    private void UpdateBadges()
    {
        var key = OrderedCriterion;
        var average = ByAverage;
        foreach (var game in Games) game.UpdateBadge(key, average);
    }

    public IEnumerable<ReviewMetric> ReviewProfile
    {
        get
        {
            var games = PlayedGames().Select(g => g.Game).ToArray();
            foreach (var (key, ru, en) in Criteria)
            {
                var values = games.Select(g => g.RatingFor(key)).OfType<int>().ToArray();
                if (values.Length == 0) continue;
                yield return new ReviewMetric(T(ru, en), values.Length, values.Average(n => Math.Min(n, 10)),
                    new RelayCommand(() =>
                    {
                        ClearLibraryFilters();
                        Order = CriterionOrder(ru, en);
                        SelectedSection = AppSection.Library;
                    }));
            }
        }
    }
}
