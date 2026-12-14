using GamerHub.Domain.Entities;
using GamerHub.UI.Helpers;
using System.IO;

namespace GamerHub.UI.ViewModels;

public sealed record GameCard(Game Data, string? Cache = null)
{
    public static string[] Statuses { get; } = ["Не начата", "Прохожу", "Пройдена", "Заброшена", "На паузе"];
    public override string ToString() => Title;
    public Guid Id => Data.Id;
    public string Title => Data.Title;
    public string Status => Statuses[(int)Data.Status];
    public string Initials => string.Concat(Title.Split(' ', StringSplitOptions.RemoveEmptyEntries)
        .Take(2).Select(word => char.ToUpperInvariant(word[0])));
    public string Accent => new[] { "#663DB3", "#116878", "#394EA1", "#993F60", "#885230" }[Id.ToByteArray()[0] % 5];
    public string? Cover => File.Exists(Data.CoverImagePath) ? Data.CoverImagePath :
        File.Exists(Cache) ? Cache : string.IsNullOrWhiteSpace(Data.CoverUrl) ? null : Data.CoverUrl;
    public string Time => TextFormatters.FormatTimeSpan(TimeSpan.FromSeconds(Data.TotalPlayTimeSeconds));
    public string Played => Data.LastPlayedAt?.ToLocalTime().ToString("dd.MM.yyyy  HH:mm") ?? "Ещё не запускалась";
    public string Score => Data.Score is null ? "Без оценки" : $"★  {Data.Score} / 10";
    public string Favorite => Data.IsFavorite ? "♥" : "♡";
    public string HideLabel => Data.Hidden ? "Вернуть в библиотеку" : "Скрыть игру";
    public bool Installed => !Data.MarkedRemoved && File.Exists(LaunchFile);
    public string Installation => Data.MarkedRemoved ? "Удалена" : Installed ? "Установлена" : "Файл не найден";
    public string InstallIcon => Installed ? "\uE73E" : "\uE7BA";
    public string InstallColor => Installed ? "#64ECD2" : "#FFC07C";
    public string InstallAction => Data.MarkedRemoved ? "Отметить как установленную" : "Пометить как удалённую";
    public string LaunchFile => string.IsNullOrWhiteSpace(Data.LaunchPath) ? Data.ExecutablePath : Data.LaunchPath;
    public string Summary => $"{Time}   ·   {Data.TotalSessionsCount} {TextFormatters.GetDeclension(Data.TotalSessionsCount, "сеанс", "сеанса", "сеансов")}";
    public string Review => string.IsNullOrWhiteSpace(Data.Review) ? "Добавьте впечатления через «Изменить»." : Data.Review;
}

public sealed record Play(GameCard Game, Session Entry)
{
    public string Date => Entry.StartTime.ToLocalTime().ToString("dd.MM.yyyy  ·  HH:mm");
    public string Time => TextFormatters.FormatTimeSpan(TimeSpan.FromSeconds(Entry.DurationSeconds));
    public string Rating => Entry.Rating == null ? "Оценить" : $"★  {Entry.Rating} / 5";
}

public sealed record AlbumFolder(Photo Preview, int Count)
{
    public string Label => Preview.Game.Data.Hidden ? "Архив · " + Preview.Game.Title : Preview.Game.Title;
    public string Summary => $"{Count} {TextFormatters.GetDeclension(Count, "снимок", "снимка", "снимков")}";
}

public sealed record Photo(GameCard Game, Screenshot Image)
{
    public string Date => Image.CreatedAt.ToLocalTime().ToString("dd.MM.yy  HH:mm");
    public string Favorite => Image.IsFavorite ? "♥" : "♡";
}

public sealed record Bar(string Label, long Seconds, long Max)
{
    public string Time => TextFormatters.FormatTimeSpan(TimeSpan.FromSeconds(Seconds));
    public double Percent => Max > 0 ? 100d * Seconds / Max : 0;
}

public static class Activity
{
    public static long Seconds(IEnumerable<Play> entries, DateTime localDay)
    {
        var start = localDay.Date.ToUniversalTime();
        var end = localDay.Date.AddDays(1).ToUniversalTime();
        return entries.Sum(p => Math.Max(0, (Math.Min(end.Ticks, p.Entry.EndTime.Ticks)
            - Math.Max(start.Ticks, p.Entry.StartTime.Ticks)) / TimeSpan.TicksPerSecond));
    }
}
