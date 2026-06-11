using System.Text.Json;
using WorldCup26.Models;

namespace WorldCup26.Services;

public static class ApiFootballParser
{
    public static IReadOnlyList<TeamDto> ParseStandings(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var list = new List<TeamDto>();
        foreach (var resp in doc.RootElement.GetProperty("response").EnumerateArray())
        foreach (var group in resp.GetProperty("league").GetProperty("standings").EnumerateArray())
        foreach (var row in group.EnumerateArray())
        {
            var team = row.GetProperty("team");
            list.Add(new TeamDto(
                team.GetProperty("id").GetInt32(),
                team.GetProperty("name").GetString()!,
                team.GetProperty("logo").GetString() ?? "",
                row.GetProperty("group").GetString() ?? ""));
        }
        return list.OrderBy(t => t.Group).ThenBy(t => t.Name).ToList();
    }

    public static IReadOnlyList<PlayerDto> ParseSquad(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var list = new List<PlayerDto>();
        foreach (var resp in doc.RootElement.GetProperty("response").EnumerateArray())
        foreach (var p in resp.GetProperty("players").EnumerateArray())
        {
            list.Add(new PlayerDto(
                p.GetProperty("id").GetInt32(),
                p.GetProperty("name").GetString()!,
                p.GetProperty("age").ValueKind == JsonValueKind.Number ? p.GetProperty("age").GetInt32() : null,
                p.GetProperty("number").ValueKind == JsonValueKind.Number ? p.GetProperty("number").GetInt32() : null,
                p.GetProperty("position").GetString() ?? "",
                p.GetProperty("photo").GetString() ?? ""));
        }
        return list;
    }

    public static IReadOnlyList<FixtureDto> ParseFixtures(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var list = new List<FixtureDto>();
        foreach (var r in doc.RootElement.GetProperty("response").EnumerateArray())
        {
            var fx = r.GetProperty("fixture");
            var venue = fx.GetProperty("venue");
            var goals = r.GetProperty("goals");
            var teams = r.GetProperty("teams");
            list.Add(new FixtureDto(
                fx.GetProperty("id").GetInt64(),
                fx.GetProperty("date").GetDateTimeOffset(),
                fx.GetProperty("status").GetProperty("short").GetString() ?? "NS",
                r.GetProperty("league").GetProperty("round").GetString() ?? "",
                string.Join(", ", new[] { venue.GetProperty("name").GetString(), venue.GetProperty("city").GetString() }
                    .Where(s => !string.IsNullOrEmpty(s))),
                ParseSide(teams.GetProperty("home"), goals.GetProperty("home")),
                ParseSide(teams.GetProperty("away"), goals.GetProperty("away"))));
        }
        return list.OrderBy(f => f.KickoffUtc).ToList();
    }

    private static SideDto ParseSide(JsonElement team, JsonElement goals) => new(
        team.GetProperty("id").GetInt32(),
        team.GetProperty("name").GetString()!,
        team.GetProperty("logo").GetString() ?? "",
        goals.ValueKind == JsonValueKind.Number ? goals.GetInt32() : null);

    public static IReadOnlyList<FixtureDto> FilterByTeams(IReadOnlyList<FixtureDto> fixtures, IReadOnlySet<int> teamIds) =>
        fixtures.Where(f => teamIds.Contains(f.Home.Id) || teamIds.Contains(f.Away.Id)).ToList();
}
