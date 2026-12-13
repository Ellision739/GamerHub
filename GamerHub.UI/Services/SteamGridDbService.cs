using Microsoft.Extensions.Configuration;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;

namespace GamerHub.UI.Services;

public class SteamGridDbService
{
    private readonly HttpClient _httpClient;

    public SteamGridDbService(HttpClient httpClient, IConfiguration configuration)
    {
        _httpClient = httpClient;
        _httpClient.BaseAddress = new Uri("https://www.steamgriddb.com/api/v2/");

        var apiKey = configuration["SteamGridDb:ApiKey"];
        _httpClient.Timeout = TimeSpan.FromSeconds(5);
        if (!string.IsNullOrWhiteSpace(apiKey))
            _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
    }

    public async Task<string?> FetchCoverUrlAsync(string gameName, CancellationToken token)
    {
        if (_httpClient.DefaultRequestHeaders.Authorization is null) return null;
        try
        {
            using var searchResponse = await _httpClient.GetAsync($"search/autocomplete/{Uri.EscapeDataString(gameName)}", token);
            if (!searchResponse.IsSuccessStatusCode) return null;

            var searchJson = await searchResponse.Content.ReadAsStringAsync(token);
            using var searchDoc = JsonDocument.Parse(searchJson);
            var dataArray = searchDoc.RootElement.GetProperty("data");

            if (dataArray.GetArrayLength() == 0) return null;
            int gameId = dataArray[0].GetProperty("id").GetInt32();

            using var gridsResponse = await _httpClient.GetAsync($"grids/game/{gameId}?dimensions=600x900", token);
            if (!gridsResponse.IsSuccessStatusCode) return null;

            var gridsJson = await gridsResponse.Content.ReadAsStringAsync(token);
            using var gridsDoc = JsonDocument.Parse(gridsJson);
            var gridsArray = gridsDoc.RootElement.GetProperty("data");

            if (gridsArray.GetArrayLength() == 0) return null;

            return gridsArray[0].GetProperty("url").GetString();
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }
}