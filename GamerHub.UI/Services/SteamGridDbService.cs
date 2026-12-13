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
    public bool Enabled => !string.IsNullOrWhiteSpace(config["SteamGridDb:ApiKey"]);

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

    private async Task<JsonElement> GetDataAsync(string endpoint, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://www.steamgriddb.com/api/v2/" + endpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", config["SteamGridDb:ApiKey"]);
        using var response = await http.SendAsync(request, token);
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token));
        return doc.RootElement.GetProperty("data").Clone();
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
            using (var output = File.Create(path + ".tmp")) png.Save(output);
            File.Move(path + ".tmp", path, true);
            return true;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or NotSupportedException or
            FormatException or InvalidOperationException or TaskCanceledException or UnauthorizedAccessException)
        {
            token.ThrowIfCancellationRequested();
            return false;
        }
    }
}
