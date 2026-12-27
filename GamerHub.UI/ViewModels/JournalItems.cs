using GamerHub.Domain.Entities;
using GamerHub.UI.Helpers;
using System.IO;
using System.ComponentModel;

namespace GamerHub.UI.ViewModels;

public sealed partial record GameCard(Game Data, string? Cache = null) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    internal void UpdateTime(long seconds)
    {
        Data.TotalPlayTimeSeconds = seconds;
        PropertyChanged?.Invoke(this, new(nameof(Time)));
        PropertyChanged?.Invoke(this, new(nameof(Summary)));
    }

    public static string[] Statuses => [T("Не начата", "Not started"), T("Прохожу", "Playing"), T("Пройдена", "Completed"), T("Заброшена", "Dropped"), T("На паузе", "On hold")];
    public override string ToString() => Title;
    public Guid Id => Data.Id;
    public string Title => Data.Title;
    public string Status => Statuses[(int)Data.Status];
    public string StatusColor => StatusPalette[(int)Data.Status];
    internal static readonly string[] StatusPalette = ["#79B9FF", "#46DFC7", "#B991FF", "#F990A6", "#FFC96F"];
    public IEnumerable<string> GenreTags => Services.SteamGenres.Split(Data.Genre).Select(Services.SteamGenres.Display);

    internal void SetStatus(Domain.Enums.GameStatus status)
    {
        Data.Status = status;
        PropertyChanged?.Invoke(this, new(nameof(Status)));
        PropertyChanged?.Invoke(this, new(nameof(StatusColor)));
    }
    public string Initials => string.Concat(Title.Split(' ', StringSplitOptions.RemoveEmptyEntries)
        .Take(2).Select(word => char.ToUpperInvariant(word[0])));
    public string Accent => new[] { "#663DB3", "#116878", "#394EA1", "#993F60", "#885230" }[Id.ToByteArray()[0] % 5];
    public System.Windows.Media.Imaging.BitmapSource? BoardTile { get; init; }
    public object? TierCover => (object?)BoardTile ?? Cover;
    public string? Cover => File.Exists(Data.CoverImagePath) ? Data.CoverImagePath :
        File.Exists(Cache) ? Cache : string.IsNullOrWhiteSpace(Data.CoverUrl) ? null : Data.CoverUrl;
    public string Time => TextFormatters.FormatTimeSpan(TimeSpan.FromSeconds(Data.TotalPlayTimeSeconds));
    public string Played => Data.LastPlayedAt?.ToLocalTime().ToString("dd.MM.yyyy  HH:mm") ?? (Installed ? T("Ещё не запускалась", "Never played") : T("Нет записанных сеансов", "No recorded sessions"));
    public const byte Masterpiece = 11;
    public static string MasterpieceLabel => T("10+ · Шедевр", "10+ · Masterpiece");
    public string Score => Data.Score switch
    {
        null => T("Без оценки", "Unrated"),
        Masterpiece => $"★  {MasterpieceLabel}",
        _ => $"★  {Data.Score} / 10"
    };
    public bool IsFavorite => Data.IsFavorite;
    internal void SetGenre(string? genre)
    {
        Data.Genre = genre;
        PropertyChanged?.Invoke(this, new(nameof(Genres)));
        PropertyChanged?.Invoke(this, new(nameof(GenreTags)));
    }

    internal void SetFavorite(bool favorite)
    {
        Data.IsFavorite = favorite;
        PropertyChanged?.Invoke(this, new(nameof(IsFavorite)));
        PropertyChanged?.Invoke(this, new(nameof(FavoriteHint)));
    }
    public string FavoriteHint => Data.IsFavorite ? T("Убрать из избранного", "Remove from favorites") : T("В избранное", "Add to favorites");
    public string Genres => string.Join(", ", GenreTags);
    public bool HasFiles { get; } = File.Exists(Data.ExecutablePath) &&
        (string.IsNullOrWhiteSpace(Data.LaunchPath) || File.Exists(Data.LaunchPath));
    public bool IsRunning { get; init; }
    public bool CanQuickPlay => Installed && !IsRunning;
    public bool Installed => !Data.MarkedRemoved && HasFiles;
    public string VisibilityAction => Data.Hidden ? T("Вернуть в библиотеку", "Restore to library") : T("Скрыть игру", "Hide game");
    public string Installation => Installed ? T("Установлена", "Installed") : T("Удалена", "Uninstalled");
    public string InstallIcon => Installed ? "\uE73E" : "\uE7BA";
    public string InstallColor => Installed ? "#64ECD2" : "#FFC07C";
    public string InstallAction => !HasFiles ? T("Указать файл игры…", "Locate game…") : Data.MarkedRemoved ? T("Отметить как установленную", "Mark as installed") : T("Отметить как удалённую", "Mark as uninstalled");
    public string LaunchFile => string.IsNullOrWhiteSpace(Data.LaunchPath) ? Data.ExecutablePath : Data.LaunchPath;
    public string Summary => $"{Time}   ·   {Data.TotalSessionsCount} {TextFormatters.GetDeclension(Data.TotalSessionsCount, T("сеанс", "session"), T("сеанса", "sessions"), T("сеансов", "sessions"))}";
}

public sealed record Play(GameCard Game, Session Entry) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    internal void UpdateTime(DateTime end, long totalSeconds)
    {
        Entry.EndTime = end;
        Entry.DurationSeconds = (int)(end - Entry.StartTime).TotalSeconds;
        Game.UpdateTime(totalSeconds);
        PropertyChanged?.Invoke(this, new(nameof(Time)));
    }

    public string? CommentPreview => Entry.Comment?.ReplaceLineEndings(" ");
    public string Date => Entry.StartTime.ToLocalTime().ToString("dd.MM.yyyy  ·  HH:mm");
    public string Time => TextFormatters.FormatTimeSpan(TimeSpan.FromSeconds(Entry.DurationSeconds));
    public string Rating => Entry.Rating is >= 1 and <= 5
        ? new string('★', Entry.Rating.Value) + new string('☆', 5 - Entry.Rating.Value)
        : T("Оценить", "Rate");
    public string RatingColor => Entry.Rating == null ? "#F3EFFC" : "#FFD483";
}

public sealed record AlbumTarget(Guid Id, string Title, bool Hidden = false, bool Standalone = false, bool IsFavorite = false, string? Picture = null)
{
    public bool IsFavorite { get; internal set; } = IsFavorite;
    public static AlbumTarget From(GameCard card) => new(card.Id, card.Data.AlbumName ?? card.Title, card.Data.Hidden, IsFavorite: card.Data.AlbumFavorite, Picture: card.Cover);
    public override string ToString() => Title;
}

public sealed record AlbumFolder(AlbumTarget Owner, Photo? Preview, int Count) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    internal void SetFavorite(bool value)
    {
        Owner.IsFavorite = value;
        PropertyChanged?.Invoke(this, new(nameof(IsFavorite)));
        PropertyChanged?.Invoke(this, new(nameof(FavoriteHint)));
    }

    public override string ToString() => $"{Label} · {Summary}";
    public string Label => Owner.Title;
    private static readonly (string Top, string Tab)[] Palette =
        [("#B79AF9", "#6943BE"), ("#57CEBE", "#226C85"), ("#86B6FF", "#4751BD"), ("#F898BD", "#9E3C74"), ("#F9B772", "#B15648")];
    private int Tone => Owner.Id.ToByteArray()[0] % Palette.Length;
    public string TopColor => Palette[Tone].Top;
    public string TabColor => Palette[Tone].Tab;
    public string LastPhoto => Preview == null ? T("Пока пусто", "Empty folder") : Preview.Date;
    public bool IsFavorite => Owner.IsFavorite;
    public string FavoriteHint => IsFavorite ? T("Убрать папку из избранного", "Remove folder from favorites") : T("Добавить папку в избранное", "Add folder to favorites");
    public string Summary => $"{Count} {TextFormatters.GetDeclension(Count, T("файл", "file"), T("файла", "files"), T("файлов", "files"))}";
}

public sealed record Photo(AlbumTarget Game, Screenshot Image) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    internal void SetFavorite(bool value)
    {
        Image.IsFavorite = value;
        PropertyChanged?.Invoke(this, new(nameof(IsFavorite)));
        PropertyChanged?.Invoke(this, new(nameof(FavoriteHint)));
    }

    public bool IsVideo => string.Equals(Path.GetExtension(Image.FilePath), ".mp4", StringComparison.OrdinalIgnoreCase);
    public string? PreviewPath => IsVideo ? Game.Picture : Image.FilePath;
    public string Name => Path.GetFileNameWithoutExtension(Image.FilePath);
    public string SearchText => $"{Game.Title} {Name} {Image.CreatedAt.ToLocalTime():dd.MM.yyyy HH:mm}";
    public string Date => Image.CreatedAt.ToLocalTime().ToString("dd.MM.yy  HH:mm");
    public bool IsFavorite => Image.IsFavorite;
    public string FavoriteHint => IsFavorite ? T("Убрать из избранного", "Remove from favorites") : T("В избранное", "Add to favorites");
    public override string ToString() => $"{Game.Title} · {Date}";
}

public sealed record Bar(string Label, long Seconds, long Max)
{
    public string Time => TextFormatters.FormatTimeSpan(TimeSpan.FromSeconds(Seconds));
    public string Weekday => Label.Split(' ')[0];
    public double ColumnHeight => Math.Max(3, Percent * .72);
    public double Percent => Max > 0 ? 100d * Seconds / Max : 0;
}

public static class Activity
{
    public static long Seconds(IEnumerable<Play> entries, DateTime localDay) => Between(entries, localDay.Date, localDay.Date.AddDays(1));

    public static long Between(IEnumerable<Play> entries, DateTime first, DateTime until)
    {
        var start = first.ToUniversalTime();
        var end = until.ToUniversalTime();
        return entries.Sum(p => Math.Max(0, (Math.Min(end.Ticks, p.Entry.EndTime.Ticks)
            - Math.Max(start.Ticks, p.Entry.StartTime.Ticks)) / TimeSpan.TicksPerSecond));
    }
}
