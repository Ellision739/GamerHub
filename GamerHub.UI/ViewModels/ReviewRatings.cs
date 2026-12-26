using System.Text.Json;
using CommunityToolkit.Mvvm.Input;

namespace GamerHub.UI.ViewModels;

public record RatingOption(int Number, bool Filled, bool Selected, IRelayCommand Command)
{
    public bool IsMasterpiece => Number == GameCard.Masterpiece;
    public string Label => IsMasterpiece ? "10+" : Number.ToString();
}
public record ReviewRow(string Label, RatingOption[] Options, int? Score, IRelayCommand ToggleNotApplicable, string? Hint)
{
    // An absent score is still undecided. Zero is an explicit choice outside the rating scale.
    public bool NotApplicable => Score == 0;
}

public record ReviewChoice(string Label, bool Selected, IRelayCommand Command, string Color = "#BBA0FF");
public record TechnicalRow(string Label, ReviewChoice[] Choices);

public partial class MainViewModel
{
    private const string OnlineKey = "$online";
    private static readonly (string Key, string Ru, string En)[] Criteria =
    [
        ("gameplay", "Геймплей", "Gameplay"), ("story", "Сюжет", "Story"),
        ("visuals", "Графика", "Graphics"), ("difficulty", "Баланс сложности", "Difficulty balance"),
        ("sound", "Звук и музыка", "Sound & music"), ("atmosphere", "Атмосфера", "Atmosphere"),
        ("direction", "Режиссура", "Direction"), ("balance", "Игровой баланс", "Game balance"),
        ("variety", "Разнообразие", "Variety"), ("replay", "Реиграбельность", "Replayability"),
        ("fun", "Удовольствие от игры", "Fun")
    ];

    private static readonly (string Key, string Ru, string En)[] OnlineCriteria =
    [
        ("teamwork", "Взаимодействие игроков", "Teamwork"),
        ("netcode", "Качество соединения", "Connection quality")
    ];

    private static bool IsOnline(Dictionary<string, int> scores)
    {
        if (scores.TryGetValue(OnlineKey, out var mode)) return mode == 1;
        // Preserve the mode of existing multiplayer and co-op reviews, including custom sets.
        return scores.GetValueOrDefault("$template") is 2 or 3 ||
            OnlineCriteria.Any(c => scores.GetValueOrDefault(c.Key) > 0);
    }

    public ReviewChoice[] ReviewModes
    {
        get
        {
            if (Selected is not { } game) return [];
            bool online = IsOnline(Scores(game));
            return
            [
                new(T("Несетевая", "Offline"), !online, ModeCommand(game.Id, false)),
                new(T("Сетевая", "Online"), online, ModeCommand(game.Id, true))
            ];
        }
    }

    private IRelayCommand ModeCommand(Guid id, bool online) => new RelayCommand(() => Try(() =>
    {
        if (Selected?.Id != id) return;
        var scores = Scores(Selected);
        if (IsOnline(scores) == online) return;
        scores[OnlineKey] = online ? 1 : 0;
        SaveScores(Selected, scores);
        OnPropertyChanged(nameof(ReviewModes));
        OnPropertyChanged(nameof(ReviewRows));
    }));

    private static Dictionary<string, int> Scores(GameCard game) =>
        JsonSerializer.Deserialize<Dictionary<string, int>>(game.Data.ReviewScores ?? "{}") ?? [];

    public IEnumerable<ReviewRow> ReviewRows
    {
        get
        {
            if (Selected is not { } game) yield break;
            var scores = Scores(game);
            var criteria = IsOnline(scores) ? Criteria.Concat(OnlineCriteria) : Criteria;
            foreach (var (key, ru, en) in criteria)
            {
                int? value = scores.TryGetValue(key, out var saved) ? saved : null;
                var options = Enumerable.Range(1, GameCard.Masterpiece).Select(n =>
                    new RatingOption(n, n <= value, n == value, ScoreCommand(game.Id, key, n)));
                var hint = key == "netcode" ? T("Были ли задержки, рассинхронизация или обрывы связи во время игры?",
                    "Did you experience lag, desync or disconnects while playing?") : null;
                yield return new ReviewRow(T(ru, en), options.ToArray(), value, ScoreCommand(game.Id, key, 0), hint);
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

    public TechnicalRow[] TechnicalRows
    {
        get
        {
            if (Selected is not { } game) return [];
            var scores = Scores(game);
            ReviewChoice Choice(string key, int value, string label, string color = "#CBB7FD") =>
                new(label, scores.TryGetValue(key, out var saved) && saved == value,
                    ScoreCommand(game.Id, key, value, nameof(TechnicalRows)), color);
            return
            [
                new(T("Оптимизация", "Optimization"),
                [
                    Choice("optimization", 1, T("Хорошая", "Good"), "#68E7D1"),
                    Choice("optimization", 2, T("Плохая", "Poor"), "#FF95AD")
                ]),
                new(T("Баги и вылеты", "Bugs & crashes"),
                [
                    Choice("bugs", 1, T("Не заметил", "None noticed"), "#68E7D1"),
                    Choice("bugs", 2, T("Мелкие", "Minor"), "#FFD483"),
                    Choice("bugs", 3, T("Критические", "Critical"), "#FF95AD")
                ])
            ];
        }
    }

    private void RefreshReview()
    {
        OnPropertyChanged(nameof(ReviewModes));
        OnPropertyChanged(nameof(ReviewRows));
        OnPropertyChanged(nameof(TechnicalRows));
    }
}
