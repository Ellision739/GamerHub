using Microsoft.Extensions.Configuration;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Media.Imaging;

namespace GamerHub.UI.Services;

public sealed class SteamGridDbService(HttpClient http, IConfiguration config, JournalStore store)
{
    private string? Access => store.CoverAccess ?? config["SteamGridDb:ApiKey"];
    public bool Enabled => !string.IsNullOrWhiteSpace(Access);

    public async Task ConnectAsync(string key, CancellationToken token)
    {
        key = key.Trim();
        if (key.Length == 0 || key.Any(char.IsWhiteSpace)) throw new InvalidOperationException(T("Скопируйте ключ целиком, без пробелов.", "Copy the full key without spaces."));
        var response = await GetResponseAsync("search/autocomplete/Portal", token, key);
        token.ThrowIfCancellationRequested();
        if (!response.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array)
            throw new InvalidOperationException(T("SteamGridDB не подтвердил ключ.", "SteamGridDB could not verify the key."));
        store.SaveCoverAccess(key);
    }

    public static string MatchKey(string title)
    {
        title = Regex.Replace(title.ToLowerInvariant(), @"\s*\((?:19|20)\d{2}\)$", "");
        title = Regex.Replace(title, @"\b(iii|ii|iv|vi|v)\b", m => m.Value switch
            { "ii" => "2", "iii" => "3", "iv" => "4", "v" => "5", _ => "6" });
        return Regex.Replace(title, @"[^\p{L}\d]", "");
    }

    public static int? SelectGame(string title, IEnumerable<(int Id, string Name)> results)
    {
        var key = MatchKey(title);
        if (key.Length == 0) return null;
        int? subtitle = null;
        foreach (var (id, name) in results)
        {
            if (MatchKey(name) == key) return id;
            if (name.Contains(':') && MatchKey(name.Split(':')[0]) == key &&
                !Regex.IsMatch(name, "toolkit|editor|manager|soundtrack|demo", RegexOptions.IgnoreCase))
                subtitle ??= id;
        }
        return subtitle;
    }

    private async Task<JsonElement> GetResponseAsync(string endpoint, CancellationToken token, string? candidate = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://www.steamgriddb.com/api/v2/" + endpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", candidate ?? Access);
        using var response = await http.SendAsync(request, token);
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token));
        return doc.RootElement.Clone();
    }

    private async Task<JsonElement> GetDataAsync(string endpoint, CancellationToken token) =>
        (await GetResponseAsync(endpoint, token)).GetProperty("data");

    public sealed record Result(int Id, string Name)
    {
        public override string ToString() => Name;
    }

    public sealed record Artwork(string Url, string Thumbnail);
    public sealed record Page(int Total, int PageCount, Artwork[] Items);

    public async Task<Result[]> SearchAsync(string title, CancellationToken token)
    {
        if (!Enabled) throw new InvalidOperationException(T("Откройте «Настройки» → «Обложки» и подключите SteamGridDB.", "Open Settings → Covers and connect SteamGridDB."));
        var data = await GetDataAsync("search/autocomplete/" + Uri.EscapeDataString(title.Trim()), token);
        var results = data.EnumerateArray().Select(e => new Result(e.GetProperty("id").GetInt32(),
            e.GetProperty("name").GetString() ?? "")).ToArray();
        int? best = SelectGame(title, results.Select(r => (r.Id, r.Name)));
        return results.OrderByDescending(r => r.Id == best).ToArray();
    }

    public static bool IsArtworkUrl(string? value) => Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && uri.Scheme == "https" && uri.Host.EndsWith(".steamgriddb.com", StringComparison.OrdinalIgnoreCase);

    public async Task<Page> LoadPageAsync(int id, int page, CancellationToken token)
    {
        var root = await GetResponseAsync($"grids/game/{id}?dimensions=600x900&page={page}", token);
        var items = new List<Artwork>();
        foreach (var grid in root.GetProperty("data").EnumerateArray())
        {
            var url = grid.GetProperty("url").GetString();
            if (!IsArtworkUrl(url)) continue;
            var thumb = grid.TryGetProperty("thumb", out var image) ? image.GetString() : null;
            items.Add(new Artwork(url!, IsArtworkUrl(thumb) ? thumb! : url!));
        }
        var total = root.GetProperty("total").GetInt32();
        var limit = Math.Max(1, root.GetProperty("limit").GetInt32());
        return new Page(total, Math.Max(1, (total + limit - 1) / limit), items.ToArray());
    }

    public async Task<bool> RestoreAsync(string url, CancellationToken token) =>
        IsArtworkUrl(url) && await CacheAsync(new Uri(url), token);

    public async Task<string?> FirstCoverAsync(int id, CancellationToken token)
    {
        var page = await LoadPageAsync(id, 0, token);
        foreach (var item in page.Items.Take(3))
            if (await RestoreAsync(item.Url, token)) return CachePath(store.Root, item.Url);
        return null;
    }

    public async Task<string> DownloadAsync(string url, CancellationToken token)
    {
        if (!await RestoreAsync(url, token))
            throw new InvalidOperationException(T("Не удалось загрузить изображение. Попробуйте другую обложку.", "Download failed. Try another cover."));
        return CachePath(store.Root, url);
    }

    public static string CachePath(string root, string url) =>
        Path.Combine(root, "Covers", Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(url))) + ".png");

    public async Task<string?> FetchCoverUrlAsync(string title, CancellationToken token)
    {
        if (!Enabled) return null;
        try
        {
            var results = await GetDataAsync("search/autocomplete/" + Uri.EscapeDataString(title), token);
            var id = SelectGame(title, results.EnumerateArray().Select(e =>
                (e.GetProperty("id").GetInt32(), e.GetProperty("name").GetString() ?? "")));
            if (id == null) return null;
            var grids = await GetDataAsync($"grids/game/{id}?dimensions=600x900", token);
            foreach (var grid in grids.EnumerateArray().Take(8))
            {
                var url = grid.GetProperty("url").GetString();
                if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != "https" ||
                    !uri.Host.EndsWith(".steamgriddb.com", StringComparison.OrdinalIgnoreCase)) continue;
                if (await CacheAsync(uri, token)) return url;
            }
        }
        catch (Exception ex) when (!token.IsCancellationRequested && ex is HttpRequestException or
            TaskCanceledException or JsonException or KeyNotFoundException or InvalidOperationException or FormatException) { }
        token.ThrowIfCancellationRequested();
        return null;
    }

    private async Task<bool> CacheAsync(Uri uri, CancellationToken token)
    {
        var path = CachePath(store.Root, uri.AbsoluteUri);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        if (File.Exists(path)) return true;
        try
        {
            // Validate and transcode before committing the URL. Some CDN images cannot be decoded by WPF.
            var bytes = await http.GetByteArrayAsync(uri, token);
            using var source = new MemoryStream(bytes);
            var frame = BitmapFrame.Create(source, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            var png = new PngBitmapEncoder();
            png.Frames.Add(frame);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using (var output = File.Create(temporary)) png.Save(output);
            File.Move(temporary, path, true);
            return true;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or NotSupportedException or
            FormatException or InvalidOperationException or TaskCanceledException or UnauthorizedAccessException)
        {
            token.ThrowIfCancellationRequested();
            return false;
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}
