using CommunityToolkit.Mvvm.Input;

namespace GamerHub.UI.ViewModels;

public record ReviewChoice(string Label, bool Selected, IRelayCommand Command, string Color = "#BBA0FF");
public record TechnicalRow(string Label, ReviewChoice[] Choices);

public partial class MainViewModel
{
    // These values and keys are stored alongside the scores. Never renumber them.
    private enum Template { Story = 1, Multiplayer = 2, Cooperative = 3, Casual = 4, Custom = 5 }
    private const string TemplateKey = "$template";
    private const string CustomPrefix = "$custom.";

    private static readonly (Template Id, string Ru, string En, string[] Keys)[] Templates =
    [
        (Template.Story, "Сюжетная", "Story-driven",
            ["gameplay", "story", "visuals", "difficulty", "sound", "atmosphere", "direction"]),
        (Template.Multiplayer, "Мультиплеер", "Multiplayer",
            ["balance", "netcode", "variety", "replay"]),
        (Template.Cooperative, "Кооператив", "Co-op",
            ["teamwork", "fun", "replay", "gameplay"]),
        (Template.Casual, "Казуальная", "Casual",
            ["gameplay", "visuals", "fun"]),
        (Template.Custom, "Свой", "Custom", [])
    ];

    private static readonly (string Key, string Ru, string En)[] Criteria =
    [
        ("gameplay", "Геймплей", "Gameplay"), ("story", "Сюжет", "Story"),
        ("visuals", "Графика", "Graphics"), ("difficulty", "Баланс сложности", "Difficulty balance"),
        ("sound", "Звук и музыка", "Sound & music"), ("atmosphere", "Атмосфера", "Atmosphere"),
        ("direction", "Режиссура", "Direction"), ("balance", "Игровой баланс", "Game balance"),
        ("netcode", "Сетевой код", "Netcode"), ("variety", "Разнообразие", "Variety"),
        ("replay", "Реиграбельность", "Replayability"), ("teamwork", "Взаимодействие игроков", "Teamwork"),
        ("fun", "Удовольствие от игры", "Fun"), ("performance", "Оптимизация и баги", "Performance & bugs")
    ];

    private static Template CurrentTemplate(Dictionary<string, int> scores)
    {
        var id = (Template)scores.GetValueOrDefault(TemplateKey);
        return Enum.IsDefined(id) ? id : Template.Story;
    }

    private static string[] CustomKeys(Dictionary<string, int> scores) =>
        Criteria.Where(c => scores.ContainsKey(CustomPrefix + c.Key)).Select(c => c.Key).ToArray();

    private static string[] VisibleKeys(Dictionary<string, int> scores)
    {
        var id = CurrentTemplate(scores);
        if (id == Template.Custom) return CustomKeys(scores);
        var keys = Templates.Single(t => t.Id == id).Keys;
        // Keep the original combined rating editable without inferring the two new answers.
        return id == Template.Story && scores.ContainsKey("performance") ? [.. keys, "performance"] : keys;
    }

    public ReviewChoice[] ReviewTemplates
    {
        get
        {
            if (Selected is not { } game) return [];
            var active = CurrentTemplate(Scores(game));
            return Templates.Select(t => new ReviewChoice(T(t.Ru, t.En), active == t.Id,
                new RelayCommand(() => ChangeTemplate(game.Id, t.Id)))).ToArray();
        }
    }

    private void ChangeTemplate(Guid id, Template template) => Try(() =>
    {
        if (Selected?.Id != id) return;
        var scores = Scores(Selected);
        if (CurrentTemplate(scores) == template) return;
        if (template == Template.Custom && CustomKeys(scores).Length == 0)
        {
            var defaults = Criteria.Select(c => c.Key).Intersect(Settings.CustomReviewCriteria).ToArray();
            foreach (var key in defaults.Length == 0 ? VisibleKeys(scores) : defaults)
                scores[CustomPrefix + key] = 1;
        }
        scores[TemplateKey] = (int)template;
        SaveScores(Selected, scores);
        RefreshReview();
    });

    public bool IsCustomReview => Selected != null && CurrentTemplate(Scores(Selected)) == Template.Custom;

    public ReviewChoice[] CustomCriteria
    {
        get
        {
            if (Selected is not { } game || !IsCustomReview) return [];
            var keys = CustomKeys(Scores(game));
            return Criteria.Select(c => new ReviewChoice(T(c.Ru, c.En), keys.Contains(c.Key),
                new RelayCommand(() => ToggleCriterion(game.Id, c.Key),
                    () => keys.Length > 1 || !keys.Contains(c.Key)), "#6CE3CF")).ToArray();
        }
    }

    private void ToggleCriterion(Guid id, string key) => Try(() =>
    {
        if (Selected?.Id != id || !IsCustomReview) return;
        var scores = Scores(Selected);
        var flag = CustomPrefix + key;
        if (scores.ContainsKey(flag) && CustomKeys(scores).Length <= 1) return;
        if (!scores.Remove(flag)) scores[flag] = 1;
        SaveScores(Selected, scores);
        RefreshReview();
    });

    public bool IsSavedReviewSet => IsCustomReview && CustomKeys(Scores(Selected!)).SequenceEqual(Settings.CustomReviewCriteria);

    [RelayCommand]
    private void RememberReviewSet() => Try(() =>
    {
        if (Selected == null || !IsCustomReview) return;
        var previous = Settings.CustomReviewCriteria;
        Settings.CustomReviewCriteria = CustomKeys(Scores(Selected));
        try { Settings.Save(DataFolder); }
        catch { Settings.CustomReviewCriteria = previous; throw; }
        OnPropertyChanged(nameof(IsSavedReviewSet));
    });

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
                    Choice("optimization", 2, T("Плохая", "Poor"), "#FF95AD"),
                    Choice("optimization", 0, "N/A")
                ]),
                new(T("Баги и вылеты", "Bugs & crashes"),
                [
                    Choice("bugs", 1, T("Не заметил", "None noticed"), "#68E7D1"),
                    Choice("bugs", 2, T("Мелкие", "Minor"), "#FFD483"),
                    Choice("bugs", 3, T("Критические", "Critical"), "#FF95AD"),
                    Choice("bugs", 0, "N/A")
                ])
            ];
        }
    }

    private void RefreshReview()
    {
        OnPropertyChanged(nameof(ReviewTemplates));
        OnPropertyChanged(nameof(IsCustomReview));
        OnPropertyChanged(nameof(CustomCriteria));
        OnPropertyChanged(nameof(IsSavedReviewSet));
        OnPropertyChanged(nameof(ReviewRows));
        OnPropertyChanged(nameof(TechnicalRows));
    }
}
