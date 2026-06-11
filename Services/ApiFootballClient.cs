using System.Text.Json;
using WorldCup26.Models;

namespace WorldCup26.Services;

public class ApiFootballClient
{
    private readonly HttpClient _http;
    private readonly bool _hasKey;

    public ApiFootballClient(HttpClient http, IConfiguration config)
    {
        _http = http;
        _http.BaseAddress ??= new Uri("https://v3.football.api-sports.io/");
        var key = config["ApiFootball:ApiKey"];
        _hasKey = !string.IsNullOrWhiteSpace(key);
        if (_hasKey) _http.DefaultRequestHeaders.Add("x-apisports-key", key);
    }

    public async Task<IReadOnlyList<TeamDto>> GetTeamsAsync() =>
        ApiFootballParser.ParseStandings(await GetAsync("standings?league=1&season=2026"));

    public async Task<IReadOnlyList<PlayerDto>> GetSquadAsync(int teamId) =>
        ApiFootballParser.ParseSquad(await GetAsync($"players/squads?team={teamId}"));

    public async Task<IReadOnlyList<FixtureDto>> GetWorldCupFixturesAsync() =>
        ApiFootballParser.ParseFixtures(await GetAsync("fixtures?league=1&season=2026"));

    public async Task<IReadOnlyList<FixtureDto>> GetFriendliesAsync(IReadOnlySet<int> participantIds) =>
        ApiFootballParser.FilterByTeams(
            ApiFootballParser.ParseFixtures(await GetAsync("fixtures?league=10&season=2026")), participantIds);

    private async Task<string> GetAsync(string path)
    {
        if (!_hasKey)
            throw new DataUnavailableException("API-Football key not configured — set ApiFootball:ApiKey in appsettings.Development.json (free key at dashboard.api-football.com).");
        HttpResponseMessage resp;
        try { resp = await _http.GetAsync(path); }
        catch (HttpRequestException ex) { throw new DataUnavailableException("API-Football unreachable.", ex); }
        if (resp.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
            throw new DataUnavailableException("API-Football rate limit reached — try again shortly.");
        if (!resp.IsSuccessStatusCode)
            throw new DataUnavailableException($"API-Football error {(int)resp.StatusCode}.");
        var body = await resp.Content.ReadAsStringAsync();
        ThrowIfApiErrors(body);
        return body;
    }

    private static void ThrowIfApiErrors(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("errors", out var errors)) return;
        if (errors.ValueKind == JsonValueKind.Object && errors.EnumerateObject().Any())
            throw new DataUnavailableException($"API-Football: {errors.EnumerateObject().First().Value.GetString()}");
        if (errors.ValueKind == JsonValueKind.Array && errors.GetArrayLength() > 0)
            throw new DataUnavailableException($"API-Football: {errors[0].GetString()}");
    }
}
