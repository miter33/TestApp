using System.Globalization;
using System.Text.Json;
using WorldCup26.Models;

namespace WorldCup26.Services;

// football-data.org v4 — free tier includes the FIFA World Cup (10 req/min).
public class FootballDataClient
{
    private readonly HttpClient _http;
    private readonly bool _hasKey;

    public FootballDataClient(HttpClient http, IConfiguration config)
    {
        _http = http;
        _http.BaseAddress ??= new Uri("https://api.football-data.org/v4/");
        var key = config["FootballData:ApiKey"];
        _hasKey = !string.IsNullOrWhiteSpace(key);
        if (_hasKey) _http.DefaultRequestHeaders.Add("X-Auth-Token", key);
    }

    public async Task<IReadOnlyList<TeamDto>> GetTeamsAsync()
    {
        using var doc = JsonDocument.Parse(await GetAsync("competitions/WC/standings"));
        var list = new List<TeamDto>();
        foreach (var standing in doc.RootElement.GetProperty("standings").EnumerateArray())
        {
            if (standing.GetProperty("type").GetString() != "TOTAL") continue;
            var group = PrettyGroup(standing.TryGetProperty("group", out var g) ? g.GetString() : null);
            foreach (var row in standing.GetProperty("table").EnumerateArray())
            {
                var team = row.GetProperty("team");
                list.Add(new TeamDto(
                    team.GetProperty("id").GetInt32(),
                    team.GetProperty("name").GetString()!,
                    team.GetProperty("crest").GetString() ?? "",
                    group));
            }
        }
        return list.OrderBy(t => t.Group).ThenBy(t => t.Name).ToList();
    }

    public async Task<IReadOnlyList<PlayerDto>> GetSquadAsync(int teamId)
    {
        using var doc = JsonDocument.Parse(await GetAsync($"teams/{teamId}"));
        var list = new List<PlayerDto>();
        foreach (var p in doc.RootElement.GetProperty("squad").EnumerateArray())
        {
            list.Add(new PlayerDto(
                p.GetProperty("id").GetInt32(),
                p.GetProperty("name").GetString()!,
                AgeFrom(p.TryGetProperty("dateOfBirth", out var dob) ? dob.GetString() : null),
                p.TryGetProperty("shirtNumber", out var n) && n.ValueKind == JsonValueKind.Number ? n.GetInt32() : null,
                p.TryGetProperty("position", out var pos) ? pos.GetString() ?? "" : "",
                ""));
        }
        return list;
    }

    public async Task<IReadOnlyList<FixtureDto>> GetWorldCupFixturesAsync()
    {
        using var doc = JsonDocument.Parse(await GetAsync("competitions/WC/matches"));
        var list = new List<FixtureDto>();
        foreach (var m in doc.RootElement.GetProperty("matches").EnumerateArray())
        {
            var stage = m.GetProperty("stage").GetString() ?? "";
            var group = m.TryGetProperty("group", out var g) && g.ValueKind == JsonValueKind.String ? g.GetString() : null;
            var fullTime = m.GetProperty("score").GetProperty("fullTime");
            list.Add(new FixtureDto(
                m.GetProperty("id").GetInt64(),
                m.GetProperty("utcDate").GetDateTimeOffset(),
                MapStatus(m.GetProperty("status").GetString() ?? ""),
                group is not null ? PrettyGroup(group) : PrettyStage(stage),
                m.TryGetProperty("venue", out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "",
                ParseSide(m.GetProperty("homeTeam"), fullTime.GetProperty("home")),
                ParseSide(m.GetProperty("awayTeam"), fullTime.GetProperty("away"))));
        }
        return list.OrderBy(f => f.KickoffUtc).ToList();
    }

    private static SideDto ParseSide(JsonElement team, JsonElement goals) => new(
        team.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.Number ? id.GetInt32() : 0,
        team.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString()! : "TBD",
        team.TryGetProperty("crest", out var c) && c.ValueKind == JsonValueKind.String ? c.GetString()! : "",
        goals.ValueKind == JsonValueKind.Number ? goals.GetInt32() : null);

    private async Task<string> GetAsync(string path)
    {
        if (!_hasKey)
            throw new DataUnavailableException("football-data.org key not configured — free key at football-data.org/client/register, set FootballData:ApiKey in appsettings.Development.json.");
        HttpResponseMessage resp;
        try { resp = await _http.GetAsync(path); }
        catch (HttpRequestException ex) { throw new DataUnavailableException("football-data.org unreachable.", ex); }
        if (resp.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
            throw new DataUnavailableException("football-data.org rate limit reached (10 req/min on free tier) — try again shortly.");
        if (!resp.IsSuccessStatusCode)
            throw new DataUnavailableException($"football-data.org error {(int)resp.StatusCode}.");
        return await resp.Content.ReadAsStringAsync();
    }

    private static string MapStatus(string s) => s switch
    {
        "SCHEDULED" or "TIMED" => "NS",
        "IN_PLAY" => "LIVE",
        "PAUSED" => "HT",
        "FINISHED" => "FT",
        "POSTPONED" => "PST",
        "CANCELLED" => "CANC",
        _ => s,
    };

    private static string PrettyGroup(string? group) =>
        string.IsNullOrEmpty(group) ? "" : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(group.Replace('_', ' ').ToLowerInvariant());

    private static string PrettyStage(string stage) => stage switch
    {
        "LAST_32" => "Round of 32",
        "LAST_16" => "Round of 16",
        "QUARTER_FINALS" => "Quarter-finals",
        "SEMI_FINALS" => "Semi-finals",
        "THIRD_PLACE" => "Third place",
        "FINAL" => "Final",
        _ => PrettyGroup(stage),
    };

    private static int? AgeFrom(string? dateOfBirth)
    {
        if (!DateOnly.TryParse(dateOfBirth, out var dob)) return null;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var age = today.Year - dob.Year;
        if (dob > today.AddYears(-age)) age--;
        return age;
    }
}
