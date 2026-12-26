using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GamerHub.UI.Services;

public sealed class SteamGenres(HttpClient http)
{
    public const string Adult = "18+";
    private static readonly HashSet<string> AdultTags = new(StringComparer.OrdinalIgnoreCase)
    {
        Adult, "Hentai", "Хентай", "Adult Only", "Adults Only", "Adult Only Sexual Content",
        "Erotica", "Эротика", "Pornographic", "NSFW"
    };

    public static bool ExplicitTitle(string title) => Regex.IsMatch(title,
        @"(?<!\d)18\s*\+|(?<!\p{L})(?:хентай|хентайная|hentai|nsfw|эротика|porn|порно|adults? only)(?!\p{L})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));

    private static readonly Dictionary<string, string> Genres = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Action"] = "Экшен", ["Adventure"] = "Приключения", ["Action-Adventure"] = "Экшен-приключение",
        ["RPG"] = "RPG", ["JRPG"] = "JRPG", ["Action RPG"] = "Экшен-RPG", ["Tactical RPG"] = "Тактическая RPG",
        ["Strategy"] = "Стратегия", ["RTS"] = "Стратегия", ["Simulation"] = "Симулятор", ["Sports"] = "Спорт",
        ["Racing"] = "Гонки", ["Casual"] = "Казуальная", ["Platformer"] = "Платформер", ["Puzzle"] = "Головоломка",
        ["FPS"] = "Шутер", ["Shooter"] = "Шутер", ["Third-Person Shooter"] = "Шутер",
        ["Visual Novel"] = "Визуальная новелла", ["Horror"] = "Хоррор", ["Survival Horror"] = "Хоррор",
        ["Survival"] = "Выживание", ["Fighting"] = "Файтинг", ["Souls-like"] = "Соулслайк",
        ["Roguelike"] = "Рогалик", ["Roguelite"] = "Рогалик", ["Metroidvania"] = "Метроидвания",
        ["MMORPG"] = "MMORPG", ["Stealth"] = "Стелс", ["Sandbox"] = "Песочница", ["Rhythm"] = "Ритм-игра",
        ["Point & Click"] = "Квест", ["Tower Defense"] = "Защита башен", ["City Builder"] = "Градостроительство",
        ["Open World"] = "Открытый мир", ["Co-op"] = "Кооператив", ["Puzzle Platformer"] = "Пазл-платформер",
        ["Space Sim"] = "Космический симулятор", ["Exploration"] = "Исследование", ["Management"] = "Менеджмент",
        ["Battle Royale"] = "Королевская битва", ["Cyberpunk"] = "Киберпанк", ["CRPG"] = "CRPG",
        ["Turn-Based Strategy"] = "Пошаговая стратегия", ["Psychological Horror"] = "Психологический хоррор",
        ["Detective"] = "Детектив", ["Walking Simulator"] = "Симулятор ходьбы", ["Hack and Slash"] = "Слэшер",
        ["Deckbuilding"] = "Колодостроение", ["Card Game"] = "Карточная игра", ["MOBA"] = "MOBA",
        ["Building"] = "Строительство", ["Story Rich"] = "Сюжетная игра", ["Indie"] = "Инди"
    };

    public static string[] Split(string? genres) => (genres ?? "").Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(g => AdultTags.Contains(g) ? Adult : g)
        .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(g => g != Adult).ToArray();
    public static string Display(string genre) => Locale.English ? Genres.FirstOrDefault(e => e.Value == genre).Key ?? genre : genre;
    public static string[] FilterOptions(IEnumerable<string> genres) =>
        [T("Все жанры", "All genres"), T("Без жанра", "No genre"), .. genres.Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(g => g != Adult).ThenBy(g => g, StringComparer.CurrentCultureIgnoreCase)];

    public static string? Pick(IEnumerable<string> names) => Ranked(names).FirstOrDefault();
    public static string? PickMany(IEnumerable<string> names)
    {
        var ranked = Ranked(names).Distinct().ToArray();
        var result = string.Join(", ", ranked.Take(ranked.FirstOrDefault() == Adult ? 6 : 5));
        return result.Length == 0 ? null : result;
    }

    private static IEnumerable<string> Ranked(IEnumerable<string> names) => names
        .Select(n => n.Trim())
        .Where(n => AdultTags.Contains(n) || Genres.ContainsKey(n))
        .OrderBy(n => AdultTags.Contains(n) ? -1 : n is "Action" or "Adventure" or "Casual" ? 1 : 0)
        .Select(n => AdultTags.Contains(n) ? Adult : Genres[n]);

    private static async Task<TResult?> Read<TResult>(Func<Task<TResult?>> query, CancellationToken token) where TResult : class
    {
        try { return await query(); }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException
            or InvalidOperationException or KeyNotFoundException or FormatException or RegexMatchTimeoutException)
        {
            token.ThrowIfCancellationRequested();
            return null;
        }
    }

    public async Task<int?> AppIdAsync(string title, CancellationToken token)
    {
        var match = await Read(async () =>
        {
            var query = Uri.EscapeDataString(title.Trim());
            using var search = JsonDocument.Parse(await http.GetStringAsync($"api/storesearch/?term={query}&l=english&cc=us", token));
            var results = search.RootElement.GetProperty("items").EnumerateArray()
                .Where(item => item.GetProperty("type").GetString() == "app")
                .Select(item => (item.GetProperty("id").GetInt32(), item.GetProperty("name").GetString() ?? ""));
            return SteamGridDbService.SelectGame(title, results)?.ToString();
        }, token);
        return int.TryParse(match, out var id) ? id : null;
    }

    public async Task<string?> FindAsync(string title, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var adult = ExplicitTitle(title);
        var id = await AppIdAsync(title, token);
        if (id == null) return adult ? Adult : null;

        var tags = await Read(async () =>
        {
            var html = await http.GetStringAsync($"app/{id}/?l=english&cc=us", token);
            return Regex.Matches(html, @"class\s*=\s*[""'][^""']*\bapp_tag\b[^""']*[""'][^>]*>\s*([^<]+)",
                RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1))
                .Select(m => WebUtility.HtmlDecode(m.Groups[1].Value.Trim())).ToList();
        }, token) ?? [];
        if (adult) tags.Insert(0, Adult);

        // A store page may be missing, incomplete or age-gated. Preserve its tags if the catalog fails.
        if (!tags.Any(AdultTags.Contains) || !tags.Any(Genres.ContainsKey))
        {
            var catalog = await Read(async () =>
            {
                using var details = JsonDocument.Parse(await http.GetStringAsync($"api/appdetails?appids={id}&l=english&cc=us", token));
                var game = details.RootElement.GetProperty(id.Value.ToString()).GetProperty("data");
                if (game.GetProperty("type").GetString() != "game") return null;
                var result = new List<string>();
                // Explicit sexual content only. Violence or a general mature rating is not sufficient.
                if (game.TryGetProperty("content_descriptors", out var descriptors) &&
                    descriptors.TryGetProperty("ids", out var ids) &&
                    ids.EnumerateArray().Any(i => i.TryGetInt32(out var code) && code is 3 or 4))
                    result.Add(Adult);
                if (game.TryGetProperty("genres", out var genres))
                    result.AddRange(genres.EnumerateArray().Select(e => e.GetProperty("description").GetString() ?? ""));
                return result;
            }, token);
            if (catalog != null) tags.AddRange(catalog);
        }
        return PickMany(tags);
    }
}
