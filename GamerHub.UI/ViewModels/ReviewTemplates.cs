namespace GamerHub.UI.ViewModels;

public record ReviewOutline(string Title, string[] Headings)
{
    public string Preview => string.Join(Environment.NewLine, Headings);
}

public partial class MainViewModel
{
    // These are writing prompts only. Choosing an outline never changes the game's ratings.
    public ReviewOutline[] ReviewOutlines =>
    [
        new(T("Короткая", "Quick take"),
        [
            T("Общее впечатление", "Overall impression"),
            T("Сильные стороны", "Highlights"),
            T("Недостатки", "Drawbacks")
        ]),
        new(T("Сюжетная", "Story-driven"),
        [
            T("Мир и атмосфера", "World and atmosphere"),
            T("Сюжет и персонажи", "Story and characters"),
            T("Геймплей", "Gameplay"),
            T("Финал", "Ending"),
            T("Послевкусие", "Lasting impressions")
        ]),
        new(T("Сетевая", "Multiplayer"),
        [
            T("Игровые режимы", "Game modes"),
            T("Динамика матчей", "Match pacing"),
            T("Подбор соперников", "Matchmaking"),
            T("Запоминающиеся моменты", "Memorable moments"),
            T("Общее впечатление", "Overall impression")
        ]),
        new(T("Кооперативная", "Co-op"),
        [
            T("Наша команда", "Our team"),
            T("Распределение ролей", "Team roles"),
            T("Совместное прохождение", "Playing together"),
            T("Лучшие моменты", "Highlights")
        ]),
        new(T("Казуальная", "Casual"),
        [
            T("Основная механика", "Core mechanic"),
            T("Ритм игры", "Pacing"),
            T("Разнообразие", "Variety")
        ])
    ];
}
