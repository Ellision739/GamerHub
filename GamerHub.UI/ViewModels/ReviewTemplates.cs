namespace GamerHub.UI.ViewModels;

public record ReviewOutline(string Title, string[] Questions)
{
    public string Preview => string.Join(Environment.NewLine, Questions);
}

public partial class MainViewModel
{
    // These are writing prompts only. Choosing an outline never changes the game's ratings.
    public ReviewOutline[] ReviewOutlines =>
    [
        new(T("Короткая", "Quick take"),
        [
            T("Что запомнилось больше всего?", "What stuck with me?"),
            T("Что испортило впечатление?", "What got in the way?"),
            T("Кому я бы посоветовал эту игру?", "Who would I recommend it to?")
        ]),
        new(T("Сюжетная", "Story-driven"),
        [
            T("Чего я ждал от игры?", "What did I expect?"),
            T("В какой момент история меня зацепила?", "When did the story draw me in?"),
            T("Кто из персонажей запомнился и почему?", "Which characters stayed with me, and why?"),
            T("Как играется между сюжетными сценами?", "How does it play between story scenes?"),
            T("Что я чувствовал после финала?", "How did I feel after the ending?")
        ]),
        new(T("Сетевая", "Multiplayer"),
        [
            T("В каком режиме я провёл больше всего времени?", "Which mode did I play most?"),
            T("Какой матч я до сих пор помню?", "Which match do I still remember?"),
            T("Насколько честными были матчи?", "How fair did the matches feel?"),
            T("Что мешало играть?", "What got in the way of playing?"),
            T("Ради чего я бы вернулся?", "What would bring me back?")
        ]),
        new(T("Кооперативная", "Co-op"),
        [
            T("С кем я играл?", "Who did I play with?"),
            T("Как мы распределяли роли?", "How did we split the roles?"),
            T("Какой момент мы будем вспоминать?", "Which moment will we remember?"),
            T("Захочется ли пройти ещё раз вместе?", "Would we play it together again?")
        ]),
        new(T("Казуальная", "Casual"),
        [
            T("Что хотелось сделать ещё раз?", "What did I want to do again?"),
            T("Когда игра начала повторяться?", "When did it start feeling repetitive?"),
            T("В каком настроении я бы снова её запустил?", "What mood would make me play again?")
        ])
    ];
}
