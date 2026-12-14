using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GamerHub.UI.Services;

public sealed class SteamGenres(HttpClient http)
{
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
        ["Point & Click"] = "Квест", ["Tower Defense"] = "Защита башен", ["City Builder"] = "Градостроительство"
    };

    public static string? Pick(IEnumerable<string> names) => names
        .Where(Genres.ContainsKey)
        .OrderBy(n => n is "Action" or "Adventure" or "Casual" ? 1 : 0)
        .Select(n => Genres[n]).FirstOrDefault();

    private static async Task<string?> Read(Func<Task<string?>> query, CancellationToken token)
    {
        try { return await query(); }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException
            or InvalidOperationException or KeyNotFoundException or FormatException or RegexMatchTimeoutException)
        {
            token.ThrowIfCancellationRequested();
            return null;
        }
    }

    public Task<string?> FindAsync(string title, CancellationToken token) => Read(async () =>
    {
        var query = Uri.EscapeDataString(title.Trim());
        using var search = JsonDocument.Parse(await http.GetStringAsync($"api/storesearch/?term={query}&l=english&cc=us", token));
        var results = search.RootElement.GetProperty("items").EnumerateArray()
            .Where(item => item.GetProperty("type").GetString() == "app")
            .Select(item => (item.GetProperty("id").GetInt32(), item.GetProperty("name").GetString() ?? ""));
        var id = SteamGridDbService.SelectGame(title, results);
        if (id == null) return null;

        // A store page may be unavailable or age-gated. Fall back to the catalog genres.
        var html = await Read(async () => await http.GetStringAsync($"app/{id}/?l=english&cc=us", token), token);
        if (html != null)
        {
            var tags = Regex.Matches(html, "class=\"app_tag\"[^>]*>\\s*([^<]+)", RegexOptions.None, TimeSpan.FromSeconds(1))
                .Take(10).Select(m => WebUtility.HtmlDecode(m.Groups[1].Value.Trim()));
            if (Pick(tags) is { } genre) return genre;
        }
        using var details = JsonDocument.Parse(await http.GetStringAsync($"api/appdetails?appids={id}&l=english&cc=us", token));
        var game = details.RootElement.GetProperty(id.Value.ToString()).GetProperty("data");
        if (game.GetProperty("type").GetString() != "game") return null;
        return Pick(game.GetProperty("genres").EnumerateArray().Select(e => e.GetProperty("description").GetString() ?? ""));
    }, token);
}
