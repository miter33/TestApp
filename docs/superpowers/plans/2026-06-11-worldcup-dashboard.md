# World Cup 2026 Dashboard Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A tabbed SPA dashboard (Overview · Schedule · Friendlies · Teams · News) for the 2026 World Cup, served by the existing ASP.NET Core 8 minimal API, backed by API-Football + RSS with an in-memory cache.

**Architecture:** Backend adds `Services/` (API-Football parser + client, news service, cache wrapper) and `Endpoints/ApiEndpoints.cs` registering `/api/*` routes; frontend is vanilla JS ES-modules in `wwwroot/`. All external calls go through `CachedDataService` (stale-while-error). Tests live in a new `alexg.Tests` xUnit project.

**Tech Stack:** .NET 8 minimal API, System.Text.Json, XDocument (RSS), IMemoryCache, TimeProvider, xUnit, Microsoft.AspNetCore.Mvc.Testing, vanilla JS/CSS.

**Spec note:** API-Football squads expose name/age/number/position only — squad metrics are squad size, average age, youngest/oldest, position counts (no caps/club spread). The spec is amended in Task 14.

**Conventions:** Namespaces `WorldCup26.Models` / `WorldCup26.Services` / `WorldCup26.Endpoints`. Run all commands from repo root `C:\Users\alexg`. Build: `dotnet build alexg.csproj`. Test: `dotnet test alexg.Tests`.

---

### Task 1: Test project scaffold

**Files:**
- Create: `alexg.Tests/` (xunit template)
- Modify: `alexg.csproj`

- [ ] **Step 1: Create test project and reference**

```bash
dotnet new xunit -o alexg.Tests
dotnet add alexg.Tests/alexg.Tests.csproj reference alexg.csproj
```

If the generated `alexg.Tests.csproj` targets anything other than `net8.0`, change `<TargetFramework>` to `net8.0`.

- [ ] **Step 2: Exclude test project from root project globs + InternalsVisibleTo**

The root `alexg.csproj` sits in the repo root, so its default globs would compile `alexg.Tests/**`. Add inside `<Project>`:

```xml
  <ItemGroup>
    <Compile Remove="alexg.Tests/**" />
    <Content Remove="alexg.Tests/**" />
    <None Remove="alexg.Tests/**" />
    <InternalsVisibleTo Include="alexg.Tests" />
  </ItemGroup>
```

- [ ] **Step 3: Verify both build and the placeholder test passes**

Run: `dotnet build alexg.csproj` → Build succeeded.
Run: `dotnet test alexg.Tests` → 1 passed (template `UnitTest1`).

- [ ] **Step 4: Commit**

```bash
git add alexg.csproj alexg.Tests
git commit -m "test: scaffold alexg.Tests xUnit project"
```

---

### Task 2: DTOs + standings (teams) parsing

**Files:**
- Create: `Models/Dtos.cs`
- Create: `Services/ApiFootballParser.cs`
- Create: `alexg.Tests/Fixtures/standings.json`
- Test: `alexg.Tests/ApiFootballParserTests.cs`

- [ ] **Step 1: Write DTOs (no test needed — pure records)**

`Models/Dtos.cs`:

```csharp
namespace WorldCup26.Models;

public record TeamDto(int Id, string Name, string Flag, string Group);
public record PlayerDto(int Id, string Name, int? Age, int? Number, string Position, string Photo);
public record SquadMetricsDto(int SquadSize, double? AverageAge, int? YoungestAge, int? OldestAge,
    Dictionary<string, int> PositionCounts);
public record SquadResponse(IReadOnlyList<PlayerDto> Players, SquadMetricsDto Metrics);
public record SideDto(int Id, string Name, string Flag, int? Goals);
public record FixtureDto(long Id, DateTimeOffset KickoffUtc, string Status, string Round, string Venue,
    SideDto Home, SideDto Away);
public record NewsItemDto(string Title, string Link, string Source, DateTimeOffset Published);
```

- [ ] **Step 2: Write the failing test**

`alexg.Tests/Fixtures/standings.json`:

```json
{
  "errors": [],
  "response": [{
    "league": {
      "id": 1, "season": 2026,
      "standings": [
        [
          {"group": "Group A", "team": {"id": 16, "name": "Mexico", "logo": "https://media.api-sports.io/football/teams/16.png"}},
          {"group": "Group A", "team": {"id": 10, "name": "Canada", "logo": "https://media.api-sports.io/football/teams/10.png"}}
        ],
        [
          {"group": "Group B", "team": {"id": 26, "name": "Argentina", "logo": "https://media.api-sports.io/football/teams/26.png"}}
        ]
      ]
    }
  }]
}
```

Add to `alexg.Tests/alexg.Tests.csproj` inside `<Project>`:

```xml
  <ItemGroup>
    <None Include="Fixtures/**" CopyToOutputDirectory="PreserveNewest" />
  </ItemGroup>
```

`alexg.Tests/ApiFootballParserTests.cs`:

```csharp
using WorldCup26.Services;

namespace alexg.Tests;

public class ApiFootballParserTests
{
    internal static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    [Fact]
    public void ParseStandings_FlattensGroupsAndSortsByGroupThenName()
    {
        var teams = ApiFootballParser.ParseStandings(Fixture("standings.json"));

        Assert.Equal(3, teams.Count);
        Assert.Equal(["Canada", "Mexico", "Argentina"], teams.Select(t => t.Name).ToArray());
        Assert.Equal("Group A", teams[0].Group);
        Assert.Equal("Group B", teams[2].Group);
        Assert.Equal(16, teams[1].Id);
        Assert.StartsWith("https://", teams[0].Flag);
    }
}
```

- [ ] **Step 3: Run test to verify it fails**

Run: `dotnet test alexg.Tests` — Expected: FAIL (compile error: `ApiFootballParser` does not exist).

- [ ] **Step 4: Implement parser**

`Services/ApiFootballParser.cs`:

```csharp
using System.Text.Json;
using WorldCup26.Models;

namespace WorldCup26.Services;

public static class ApiFootballParser
{
    internal static IReadOnlyList<TeamDto> ParseStandings(string json)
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
}
```

- [ ] **Step 5: Run test to verify it passes**

Run: `dotnet test alexg.Tests` — Expected: PASS.

- [ ] **Step 6: Commit**

```bash
git add Models Services alexg.Tests
git commit -m "feat: DTOs and API-Football standings parsing"
```

---

### Task 3: Squad parsing + metrics

**Files:**
- Create: `Models/SquadMetrics.cs`
- Create: `alexg.Tests/Fixtures/squad.json`
- Modify: `Services/ApiFootballParser.cs`
- Test: `alexg.Tests/ApiFootballParserTests.cs`, `alexg.Tests/SquadMetricsTests.cs`

- [ ] **Step 1: Write the failing tests**

`alexg.Tests/Fixtures/squad.json`:

```json
{
  "errors": [],
  "response": [{
    "team": {"id": 26, "name": "Argentina", "logo": "https://media.api-sports.io/football/teams/26.png"},
    "players": [
      {"id": 154, "name": "L. Messi", "age": 38, "number": 10, "position": "Attacker", "photo": "https://media.api-sports.io/football/players/154.png"},
      {"id": 730, "name": "E. Martinez", "age": 33, "number": 23, "position": "Goalkeeper", "photo": "https://media.api-sports.io/football/players/730.png"},
      {"id": 999, "name": "Young Prospect", "age": null, "number": null, "position": "Midfielder", "photo": ""}
    ]
  }]
}
```

Append to `ApiFootballParserTests`:

```csharp
    [Fact]
    public void ParseSquad_MapsPlayersIncludingNullAgeAndNumber()
    {
        var players = ApiFootballParser.ParseSquad(Fixture("squad.json"));

        Assert.Equal(3, players.Count);
        Assert.Equal("L. Messi", players[0].Name);
        Assert.Equal(38, players[0].Age);
        Assert.Equal(10, players[0].Number);
        Assert.Equal("Attacker", players[0].Position);
        Assert.Null(players[2].Age);
        Assert.Null(players[2].Number);
    }
```

`alexg.Tests/SquadMetricsTests.cs`:

```csharp
using WorldCup26.Models;

namespace alexg.Tests;

public class SquadMetricsTests
{
    [Fact]
    public void Compute_AveragesAgesIgnoringNullsAndCountsPositions()
    {
        List<PlayerDto> players =
        [
            new(1, "A", 38, 10, "Attacker", ""),
            new(2, "B", 33, 23, "Goalkeeper", ""),
            new(3, "C", null, null, "Attacker", ""),
        ];

        var m = SquadMetrics.Compute(players);

        Assert.Equal(3, m.SquadSize);
        Assert.Equal(35.5, m.AverageAge);
        Assert.Equal(33, m.YoungestAge);
        Assert.Equal(38, m.OldestAge);
        Assert.Equal(2, m.PositionCounts["Attacker"]);
        Assert.Equal(1, m.PositionCounts["Goalkeeper"]);
    }

    [Fact]
    public void Compute_EmptySquad_NullAges()
    {
        var m = SquadMetrics.Compute([]);
        Assert.Equal(0, m.SquadSize);
        Assert.Null(m.AverageAge);
        Assert.Null(m.YoungestAge);
        Assert.Null(m.OldestAge);
        Assert.Empty(m.PositionCounts);
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test alexg.Tests` — Expected: FAIL (no `ParseSquad`, no `SquadMetrics`).

- [ ] **Step 3: Implement**

Append to `ApiFootballParser`:

```csharp
    internal static IReadOnlyList<PlayerDto> ParseSquad(string json)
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
```

`Models/SquadMetrics.cs`:

```csharp
namespace WorldCup26.Models;

public static class SquadMetrics
{
    public static SquadMetricsDto Compute(IReadOnlyList<PlayerDto> players)
    {
        var ages = players.Where(p => p.Age.HasValue).Select(p => p.Age!.Value).ToList();
        return new SquadMetricsDto(
            players.Count,
            ages.Count > 0 ? Math.Round(ages.Average(), 1) : null,
            ages.Count > 0 ? ages.Min() : null,
            ages.Count > 0 ? ages.Max() : null,
            players.GroupBy(p => p.Position).ToDictionary(g => g.Key, g => g.Count()));
    }
}
```

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test alexg.Tests` — Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add Models Services alexg.Tests
git commit -m "feat: squad parsing and squad metrics"
```

---

### Task 4: Fixture parsing + participant filter

**Files:**
- Create: `alexg.Tests/Fixtures/fixtures.json`
- Modify: `Services/ApiFootballParser.cs`
- Test: `alexg.Tests/ApiFootballParserTests.cs`

- [ ] **Step 1: Write the failing tests**

`alexg.Tests/Fixtures/fixtures.json`:

```json
{
  "errors": [],
  "response": [
    {
      "fixture": {"id": 200, "date": "2026-06-12T20:00:00+00:00", "status": {"short": "NS"}, "venue": {"name": "SoFi Stadium", "city": "Los Angeles"}},
      "league": {"id": 1, "round": "Group Stage - 1"},
      "teams": {"home": {"id": 2, "name": "France", "logo": "https://media.api-sports.io/football/teams/2.png"},
                "away": {"id": 26, "name": "Argentina", "logo": "https://media.api-sports.io/football/teams/26.png"}},
      "goals": {"home": null, "away": null}
    },
    {
      "fixture": {"id": 100, "date": "2026-06-11T20:00:00+00:00", "status": {"short": "FT"}, "venue": {"name": "Estadio Azteca", "city": "Mexico City"}},
      "league": {"id": 1, "round": "Group Stage - 1"},
      "teams": {"home": {"id": 16, "name": "Mexico", "logo": "https://media.api-sports.io/football/teams/16.png"},
                "away": {"id": 10, "name": "Canada", "logo": "https://media.api-sports.io/football/teams/10.png"}},
      "goals": {"home": 2, "away": 1}
    }
  ]
}
```

Append to `ApiFootballParserTests`:

```csharp
    [Fact]
    public void ParseFixtures_MapsFieldsAndSortsByKickoff()
    {
        var fixtures = ApiFootballParser.ParseFixtures(Fixture("fixtures.json"));

        Assert.Equal(2, fixtures.Count);
        Assert.Equal(100, fixtures[0].Id); // earlier kickoff first
        Assert.Equal("FT", fixtures[0].Status);
        Assert.Equal("Group Stage - 1", fixtures[0].Round);
        Assert.Equal("Estadio Azteca, Mexico City", fixtures[0].Venue);
        Assert.Equal(2, fixtures[0].Home.Goals);
        Assert.Equal(1, fixtures[0].Away.Goals);
        Assert.Null(fixtures[1].Home.Goals);
        Assert.Equal(DateTimeOffset.Parse("2026-06-11T20:00:00+00:00"), fixtures[0].KickoffUtc);
    }

    [Fact]
    public void FilterByTeams_KeepsFixturesWithAtLeastOneParticipant()
    {
        var fixtures = ApiFootballParser.ParseFixtures(Fixture("fixtures.json"));
        var filtered = ApiFootballParser.FilterByTeams(fixtures, new HashSet<int> { 26 });

        Assert.Single(filtered);
        Assert.Equal(200, filtered[0].Id);
    }
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test alexg.Tests` — Expected: FAIL (no `ParseFixtures` / `FilterByTeams`).

- [ ] **Step 3: Implement**

Append to `ApiFootballParser`:

```csharp
    internal static IReadOnlyList<FixtureDto> ParseFixtures(string json)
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

    internal static IReadOnlyList<FixtureDto> FilterByTeams(IReadOnlyList<FixtureDto> fixtures, IReadOnlySet<int> teamIds) =>
        fixtures.Where(f => teamIds.Contains(f.Home.Id) || teamIds.Contains(f.Away.Id)).ToList();
```

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test alexg.Tests` — Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add Services alexg.Tests
git commit -m "feat: fixture parsing and participant filter"
```

---

### Task 5: ApiFootballClient (HTTP + error handling)

**Files:**
- Create: `Services/DataUnavailableException.cs`
- Create: `Services/ApiFootballClient.cs`
- Test: `alexg.Tests/ApiFootballClientTests.cs`

- [ ] **Step 1: Write the failing tests**

`alexg.Tests/ApiFootballClientTests.cs`:

```csharp
using System.Net;
using Microsoft.Extensions.Configuration;
using WorldCup26.Services;

namespace alexg.Tests;

public class ApiFootballClientTests
{
    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            LastRequest = request;
            return Task.FromResult(respond(request));
        }
    }

    private static IConfiguration Config(string? key) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["ApiFootball:ApiKey"] = key }).Build();

    private static ApiFootballClient Client(string? key, Func<HttpRequestMessage, HttpResponseMessage> respond, out StubHandler handler)
    {
        handler = new StubHandler(respond);
        return new ApiFootballClient(new HttpClient(handler), Config(key));
    }

    private static HttpResponseMessage Json(string body, HttpStatusCode code = HttpStatusCode.OK) =>
        new(code) { Content = new StringContent(body) };

    [Fact]
    public async Task MissingKey_ThrowsWithoutHttpCall()
    {
        var client = Client(null, _ => Json("{}"), out var handler);
        var ex = await Assert.ThrowsAsync<DataUnavailableException>(client.GetTeamsAsync);
        Assert.Contains("key not configured", ex.Message);
        Assert.Null(handler.LastRequest);
    }

    [Fact]
    public async Task RateLimit429_ThrowsDataUnavailable()
    {
        var client = Client("k", _ => Json("{}", HttpStatusCode.TooManyRequests), out _);
        var ex = await Assert.ThrowsAsync<DataUnavailableException>(client.GetWorldCupFixturesAsync);
        Assert.Contains("rate limit", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ApiErrorsObject_ThrowsDataUnavailable()
    {
        var body = """{"errors": {"token": "Error/Missing application key"}, "response": []}""";
        var client = Client("k", _ => Json(body), out _);
        await Assert.ThrowsAsync<DataUnavailableException>(client.GetTeamsAsync);
    }

    [Fact]
    public async Task GetTeams_SendsKeyHeaderAndParsesResponse()
    {
        var client = Client("secret", _ => Json(ApiFootballParserTests.Fixture("standings.json")), out var handler);
        var teams = await client.GetTeamsAsync();
        Assert.Equal(3, teams.Count);
        Assert.Equal("secret", handler.LastRequest!.Headers.GetValues("x-apisports-key").Single());
        Assert.Contains("standings?league=1&season=2026", handler.LastRequest.RequestUri!.ToString());
    }

    [Fact]
    public async Task GetFriendlies_FiltersToParticipants()
    {
        var client = Client("k", _ => Json(ApiFootballParserTests.Fixture("fixtures.json")), out var handler);
        var fixtures = await client.GetFriendliesAsync(new HashSet<int> { 26 });
        Assert.Single(fixtures);
        Assert.Contains("fixtures?league=10&season=2026", handler.LastRequest!.RequestUri!.ToString());
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test alexg.Tests` — Expected: FAIL (types missing).

- [ ] **Step 3: Implement**

`Services/DataUnavailableException.cs`:

```csharp
namespace WorldCup26.Services;

public class DataUnavailableException(string reason, Exception? inner = null) : Exception(reason, inner);
```

`Services/ApiFootballClient.cs`:

```csharp
using System.Text.Json;
using WorldCup26.Models;

namespace WorldCup26.Services;

public interface IFootballApi
{
    Task<IReadOnlyList<TeamDto>> GetTeamsAsync();
    Task<IReadOnlyList<PlayerDto>> GetSquadAsync(int teamId);
    Task<IReadOnlyList<FixtureDto>> GetWorldCupFixturesAsync();
    Task<IReadOnlyList<FixtureDto>> GetFriendliesAsync(IReadOnlySet<int> participantIds);
}

public class ApiFootballClient : IFootballApi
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
            throw new DataUnavailableException("API-Football key not configured (set ApiFootball:ApiKey in appsettings.Development.json).");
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

    internal static void ThrowIfApiErrors(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("errors", out var errors)) return;
        if (errors.ValueKind == JsonValueKind.Object && errors.EnumerateObject().Any())
            throw new DataUnavailableException($"API-Football: {errors.EnumerateObject().First().Value.GetString()}");
        if (errors.ValueKind == JsonValueKind.Array && errors.GetArrayLength() > 0)
            throw new DataUnavailableException($"API-Football: {errors[0].GetString()}");
    }
}
```

Note: `IConfiguration` lives in `Microsoft.Extensions.Configuration` (already referenced by the web SDK). In the test project add the package if the build complains:
`dotnet add alexg.Tests package Microsoft.Extensions.Configuration --version 8.*`

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test alexg.Tests` — Expected: PASS (all so far).

- [ ] **Step 5: Commit**

```bash
git add Services alexg.Tests
git commit -m "feat: ApiFootballClient with key/rate-limit/error handling"
```

---

### Task 6: CachedDataService (stale-while-error)

**Files:**
- Create: `Services/CachedDataService.cs`
- Test: `alexg.Tests/CachedDataServiceTests.cs`

- [ ] **Step 1: Write the failing tests**

`alexg.Tests/CachedDataServiceTests.cs`:

```csharp
using Microsoft.Extensions.Caching.Memory;
using WorldCup26.Services;

namespace alexg.Tests;

public class CachedDataServiceTests
{
    private sealed class FakeClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.Parse("2026-06-11T00:00:00Z");
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(15);

    private static (CachedDataService Svc, FakeClock Clock) Make()
    {
        var clock = new FakeClock();
        return (new CachedDataService(new MemoryCache(new MemoryCacheOptions()), clock), clock);
    }

    [Fact]
    public async Task FreshEntry_FactoryCalledOnce()
    {
        var (svc, _) = Make();
        var calls = 0;
        Func<Task<string>> factory = () => { calls++; return Task.FromResult("v1"); };

        Assert.Equal("v1", await svc.GetAsync("k", Ttl, factory));
        Assert.Equal("v1", await svc.GetAsync("k", Ttl, factory));
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task ExpiredEntry_Refetches()
    {
        var (svc, clock) = Make();
        var calls = 0;
        Func<Task<string>> factory = () => Task.FromResult($"v{++calls}");

        await svc.GetAsync("k", Ttl, factory);
        clock.Now += TimeSpan.FromMinutes(16);
        Assert.Equal("v2", await svc.GetAsync("k", Ttl, factory));
    }

    [Fact]
    public async Task ExpiredEntry_FactoryFails_ServesStale()
    {
        var (svc, clock) = Make();
        await svc.GetAsync("k", Ttl, () => Task.FromResult("stale"));
        clock.Now += TimeSpan.FromMinutes(16);

        var result = await svc.GetAsync<string>("k", Ttl, () => throw new DataUnavailableException("down"));
        Assert.Equal("stale", result);
    }

    [Fact]
    public async Task NoEntry_FactoryFails_Throws()
    {
        var (svc, _) = Make();
        await Assert.ThrowsAsync<DataUnavailableException>(
            () => svc.GetAsync<string>("k", Ttl, () => throw new DataUnavailableException("down")));
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test alexg.Tests` — Expected: FAIL (`CachedDataService` missing).

- [ ] **Step 3: Implement**

`Services/CachedDataService.cs`:

```csharp
using Microsoft.Extensions.Caching.Memory;

namespace WorldCup26.Services;

public class CachedDataService(IMemoryCache cache, TimeProvider clock)
{
    private sealed record Entry(object Value, DateTimeOffset FreshUntil);

    public async Task<T> GetAsync<T>(string key, TimeSpan ttl, Func<Task<T>> factory)
    {
        var entry = cache.Get<Entry>(key);
        if (entry is not null && clock.GetUtcNow() < entry.FreshUntil)
            return (T)entry.Value;
        try
        {
            var value = await factory();
            cache.Set(key, new Entry(value!, clock.GetUtcNow() + ttl));
            return value;
        }
        catch when (entry is not null)
        {
            return (T)entry.Value; // stale-while-error
        }
    }
}
```

Test project may need: `dotnet add alexg.Tests package Microsoft.Extensions.Caching.Memory --version 8.*`

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test alexg.Tests` — Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add Services alexg.Tests
git commit -m "feat: CachedDataService with stale-while-error"
```

---

### Task 7: NewsService (RSS parse, merge, degradation)

**Files:**
- Create: `Services/NewsService.cs`
- Test: `alexg.Tests/NewsServiceTests.cs`

- [ ] **Step 1: Write the failing tests**

`alexg.Tests/NewsServiceTests.cs`:

```csharp
using WorldCup26.Models;
using WorldCup26.Services;

namespace alexg.Tests;

public class NewsServiceTests
{
    private const string SampleRss = """
        <?xml version="1.0" encoding="UTF-8"?>
        <rss version="2.0"><channel>
          <title>Feed</title>
          <item><title>Headline One</title><link>https://x/1</link><pubDate>Thu, 11 Jun 2026 10:00:00 GMT</pubDate></item>
          <item><title>Headline Two</title><link>https://x/2</link><pubDate>Thu, 11 Jun 2026 12:00:00 GMT</pubDate></item>
          <item><title></title><link>https://x/3</link><pubDate>Thu, 11 Jun 2026 13:00:00 GMT</pubDate></item>
        </channel></rss>
        """;

    [Fact]
    public void ParseRss_MapsItemsAndSkipsEmptyTitles()
    {
        var items = NewsService.ParseRss(SampleRss, "BBC Sport");
        Assert.Equal(2, items.Count);
        Assert.Equal("Headline One", items[0].Title);
        Assert.Equal("https://x/1", items[0].Link);
        Assert.Equal("BBC Sport", items[0].Source);
        Assert.Equal(DateTimeOffset.Parse("2026-06-11T10:00:00Z"), items[0].Published);
    }

    [Fact]
    public void Merge_OrdersNewestFirstAndDedupesByTitle()
    {
        List<NewsItemDto> a = [new("Same", "https://a", "BBC Sport", DateTimeOffset.Parse("2026-06-11T10:00:00Z"))];
        List<NewsItemDto> b =
        [
            new("Same", "https://b", "ESPN", DateTimeOffset.Parse("2026-06-11T09:00:00Z")),
            new("Newer", "https://c", "ESPN", DateTimeOffset.Parse("2026-06-11T12:00:00Z")),
        ];

        var merged = NewsService.Merge([a, b]);

        Assert.Equal(2, merged.Count);
        Assert.Equal("Newer", merged[0].Title);
        Assert.Equal("https://a", merged[1].Link); // first occurrence wins
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test alexg.Tests` — Expected: FAIL (`NewsService` missing).

- [ ] **Step 3: Implement**

`Services/NewsService.cs`:

```csharp
using System.Xml.Linq;
using WorldCup26.Models;

namespace WorldCup26.Services;

public class NewsService(IHttpClientFactory httpFactory)
{
    internal static readonly (string Source, string Url)[] Feeds =
    [
        ("BBC Sport", "https://feeds.bbci.co.uk/sport/football/rss.xml"),
        ("ESPN", "https://www.espn.com/espn/rss/soccer/news"),
    ];

    public async Task<IReadOnlyList<NewsItemDto>> GetNewsAsync()
    {
        var client = httpFactory.CreateClient("news");
        var feeds = new List<IReadOnlyList<NewsItemDto>>();
        foreach (var (source, url) in Feeds)
        {
            try { feeds.Add(ParseRss(await client.GetStringAsync(url), source)); }
            catch { /* single-feed failure tolerated; throw below only if all fail */ }
        }
        if (feeds.Count == 0)
            throw new DataUnavailableException("All news feeds failed.");
        return Merge(feeds);
    }

    internal static IReadOnlyList<NewsItemDto> ParseRss(string xml, string source) =>
        XDocument.Parse(xml).Descendants("item")
            .Select(i => new NewsItemDto(
                ((string?)i.Element("title") ?? "").Trim(),
                (string?)i.Element("link") ?? "",
                source,
                DateTimeOffset.TryParse((string?)i.Element("pubDate"), out var d) ? d : DateTimeOffset.MinValue))
            .Where(n => n.Title.Length > 0)
            .ToList();

    internal static IReadOnlyList<NewsItemDto> Merge(IEnumerable<IReadOnlyList<NewsItemDto>> feeds) =>
        feeds.SelectMany(f => f)
            .GroupBy(n => n.Title)
            .Select(g => g.First())
            .OrderByDescending(n => n.Published)
            .ToList();
}
```

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test alexg.Tests` — Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add Services alexg.Tests
git commit -m "feat: NewsService with RSS parse, merge, single-feed degradation"
```

---

### Task 8: API endpoints + Program wiring

**Files:**
- Create: `Endpoints/ApiEndpoints.cs`
- Modify: `Program.cs` (full replacement below)
- Modify: `appsettings.Development.json`
- Test: `alexg.Tests/ApiEndpointTests.cs`

- [ ] **Step 1: Write the failing tests**

Add package: `dotnet add alexg.Tests package Microsoft.AspNetCore.Mvc.Testing --version 8.*`

`alexg.Tests/ApiEndpointTests.cs`:

```csharp
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WorldCup26.Models;
using WorldCup26.Services;

namespace alexg.Tests;

public class ApiEndpointTests
{
    private sealed class StubApi : IFootballApi
    {
        public Func<Task<IReadOnlyList<TeamDto>>> Teams { get; set; } =
            () => Task.FromResult<IReadOnlyList<TeamDto>>([new(16, "Mexico", "flag.png", "Group A")]);
        public Task<IReadOnlyList<TeamDto>> GetTeamsAsync() => Teams();
        public Task<IReadOnlyList<PlayerDto>> GetSquadAsync(int teamId) =>
            Task.FromResult<IReadOnlyList<PlayerDto>>([new(1, "P", 30, 9, "Attacker", "")]);
        public Task<IReadOnlyList<FixtureDto>> GetWorldCupFixturesAsync() =>
            Task.FromResult<IReadOnlyList<FixtureDto>>([]);
        public Task<IReadOnlyList<FixtureDto>> GetFriendliesAsync(IReadOnlySet<int> ids) =>
            Task.FromResult<IReadOnlyList<FixtureDto>>([]);
    }

    private static HttpClient ClientWith(StubApi stub) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.ConfigureServices(s =>
        {
            s.RemoveAll<IFootballApi>();
            s.AddSingleton<IFootballApi>(stub);
        })).CreateClient();

    [Fact]
    public async Task Teams_ReturnsOkWithCamelCaseJson()
    {
        var resp = await ClientWith(new StubApi()).GetAsync("/api/teams");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var teams = await resp.Content.ReadFromJsonAsync<List<TeamDto>>();
        Assert.Single(teams!);
        Assert.Equal("Mexico", teams![0].Name);
    }

    [Fact]
    public async Task Squad_ReturnsPlayersAndMetrics()
    {
        var resp = await ClientWith(new StubApi()).GetAsync("/api/teams/16/squad");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var squad = await resp.Content.ReadFromJsonAsync<SquadResponse>();
        Assert.Single(squad!.Players);
        Assert.Equal(1, squad.Metrics.SquadSize);
        Assert.Equal(30, squad.Metrics.AverageAge);
    }

    [Fact]
    public async Task Teams_WhenSourceFails_Returns503WithReason()
    {
        var stub = new StubApi { Teams = () => throw new DataUnavailableException("rate limit reached") };
        var resp = await ClientWith(stub).GetAsync("/api/teams");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, resp.StatusCode);
        var body = await resp.Content.ReadFromJsonAsync<Dictionary<string, string>>();
        Assert.Equal("rate limit reached", body!["reason"]);
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test alexg.Tests` — Expected: FAIL (no `Program` partial / endpoints).

- [ ] **Step 3: Implement endpoints and rewrite Program.cs**

`Endpoints/ApiEndpoints.cs`:

```csharp
using WorldCup26.Models;
using WorldCup26.Services;

namespace WorldCup26.Endpoints;

public static class ApiEndpoints
{
    public static void MapApiEndpoints(this WebApplication app)
    {
        var api = app.MapGroup("/api");

        api.MapGet("/teams", (CachedDataService cache, IFootballApi fb) =>
            Guard(() => cache.GetAsync("teams", TimeSpan.FromHours(24), fb.GetTeamsAsync)));

        api.MapGet("/teams/{id:int}/squad", (int id, CachedDataService cache, IFootballApi fb) =>
            Guard(async () =>
            {
                var players = await cache.GetAsync($"squad:{id}", TimeSpan.FromHours(24), () => fb.GetSquadAsync(id));
                return new SquadResponse(players, SquadMetrics.Compute(players));
            }));

        api.MapGet("/fixtures/worldcup", (CachedDataService cache, IFootballApi fb) =>
            Guard(() => cache.GetAsync("fixtures:wc", TimeSpan.FromMinutes(15), fb.GetWorldCupFixturesAsync)));

        api.MapGet("/fixtures/friendlies", (CachedDataService cache, IFootballApi fb) =>
            Guard(() => cache.GetAsync("fixtures:friendlies", TimeSpan.FromMinutes(60), async () =>
            {
                var teams = await cache.GetAsync("teams", TimeSpan.FromHours(24), fb.GetTeamsAsync);
                return await fb.GetFriendliesAsync(teams.Select(t => t.Id).ToHashSet());
            })));

        api.MapGet("/news", (CachedDataService cache, NewsService news) =>
            Guard(() => cache.GetAsync("news", TimeSpan.FromMinutes(15), news.GetNewsAsync)));
    }

    private static async Task<IResult> Guard<T>(Func<Task<T>> get)
    {
        try { return Results.Ok(await get()); }
        catch (DataUnavailableException ex)
        {
            return Results.Json(new { reason = ex.Message }, statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }
}
```

`Program.cs` (full replacement — the weather forecast sample is removed):

```csharp
using WorldCup26.Endpoints;
using WorldCup26.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<CachedDataService>();
builder.Services.AddHttpClient<IFootballApi, ApiFootballClient>();
builder.Services.AddHttpClient();
builder.Services.AddSingleton<NewsService>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseDefaultFiles();
app.UseStaticFiles();
app.MapApiEndpoints();

app.Run();

public partial class Program { }
```

`appsettings.Development.json` — add the key section (keep existing content):

```json
  "ApiFootball": {
    "ApiKey": ""
  }
```

(Get a free key at https://dashboard.api-football.com — until it's set, `/api/*` football routes return 503 with a clear reason; `/api/news` works without any key.)

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test alexg.Tests` — Expected: PASS (all tests).

- [ ] **Step 5: Commit**

```bash
git add Program.cs Endpoints appsettings.Development.json alexg.Tests
git commit -m "feat: /api endpoints, Program wiring, weather sample removed"
```

---

### Task 9: Frontend shell (tabs, theme, API helper)

**Files:**
- Create: `wwwroot/index.html`, `wwwroot/css/app.css`, `wwwroot/js/app.js`, `wwwroot/js/api.js`, `wwwroot/js/ui.js`
- Create (stubs): `wwwroot/js/overview.js`, `wwwroot/js/schedule.js`, `wwwroot/js/friendlies.js`, `wwwroot/js/teams.js`, `wwwroot/js/news.js`

- [ ] **Step 1: Write index.html**

```html
<!DOCTYPE html>
<html lang="en">
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width,initial-scale=1">
  <title>WC26 — World Cup 2026 Dashboard</title>
  <link rel="stylesheet" href="css/app.css">
</head>
<body>
  <header>
    <div class="brand">WC<span>26</span></div>
    <nav id="tabs">
      <a href="#overview" class="active">Overview</a>
      <a href="#schedule">Schedule</a>
      <a href="#friendlies">Friendlies</a>
      <a href="#teams">Teams</a>
      <a href="#news">News</a>
    </nav>
  </header>
  <div id="banner" hidden></div>
  <main id="view"></main>
  <script type="module" src="js/app.js"></script>
</body>
</html>
```

- [ ] **Step 2: Write css/app.css**

```css
:root {
  --bg: #0d1117; --panel: #161b22; --line: #21262d;
  --text: #e6edf3; --dim: #8b949e; --accent: #3fb950; --gold: #d29922;
}
* { box-sizing: border-box; margin: 0; }
body { background: var(--bg); color: var(--text); font: 15px/1.5 system-ui, 'Segoe UI', sans-serif; }
header { display: flex; align-items: center; gap: 24px; padding: 14px 24px; border-bottom: 1px solid var(--line); position: sticky; top: 0; background: var(--bg); z-index: 10; }
.brand { font-size: 22px; font-weight: 800; letter-spacing: -.5px; }
.brand span { color: var(--accent); }
#tabs { display: flex; gap: 4px; flex-wrap: wrap; }
#tabs a { color: var(--dim); text-decoration: none; padding: 6px 14px; border-radius: 8px; font-weight: 600; }
#tabs a.active, #tabs a:hover { color: var(--text); background: var(--panel); }
#banner { background: #5a3e00; color: #ffd687; padding: 8px 24px; }
main { max-width: 1100px; margin: 0 auto; padding: 24px; }
h2 { margin: 24px 0 12px; }
h3 { margin: 0 0 10px; }
.loading, .empty { color: var(--dim); padding: 16px 0; }
.hero { background: linear-gradient(135deg, #15301d, #0d1f33); border: 1px solid var(--line); border-radius: 14px; padding: 28px; text-align: center; }
.hero .label { color: var(--accent); text-transform: uppercase; font-size: 12px; letter-spacing: 1px; }
.hero-teams { display: flex; justify-content: center; align-items: center; gap: 20px; font-size: 24px; font-weight: 700; margin: 12px 0; }
.hero-teams img { height: 28px; vertical-align: -4px; margin-right: 8px; }
#countdown { font-size: 28px; font-weight: 800; color: var(--gold); margin-top: 10px; font-variant-numeric: tabular-nums; }
.cols { display: grid; grid-template-columns: 1fr 1fr; gap: 20px; margin-top: 20px; }
.cols section { background: var(--panel); border: 1px solid var(--line); border-radius: 14px; padding: 18px; }
.match { display: grid; grid-template-columns: 1fr auto 1fr auto; gap: 10px; align-items: center; padding: 8px 0; border-bottom: 1px solid var(--line); }
.match .home { text-align: right; }
.match img { height: 18px; vertical-align: -3px; }
.match .home img { margin-left: 8px; }
.match .away img { margin-right: 8px; }
.score { font-weight: 700; min-width: 48px; text-align: center; color: var(--dim); }
.score.played { color: var(--text); }
.match .meta { color: var(--dim); font-size: 12px; min-width: 130px; text-align: right; }
.group-grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(320px, 1fr)); gap: 16px; }
.group, .round { background: var(--panel); border: 1px solid var(--line); border-radius: 14px; padding: 16px; }
.bracket { display: flex; gap: 16px; overflow-x: auto; padding-bottom: 10px; }
.round { min-width: 300px; }
select { background: var(--panel); color: var(--text); border: 1px solid var(--line); border-radius: 8px; padding: 8px 12px; margin-bottom: 14px; font: inherit; }
.team-grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(150px, 1fr)); gap: 10px; }
.team-card { background: var(--panel); border: 1px solid var(--line); border-radius: 12px; padding: 14px; color: var(--text); cursor: pointer; display: flex; flex-direction: column; align-items: center; gap: 6px; font: inherit; }
.team-card:hover { border-color: var(--accent); }
.team-card img { height: 32px; }
.team-card small { color: var(--dim); }
.metrics { display: flex; flex-wrap: wrap; gap: 10px; margin: 14px 0; }
.metric { background: var(--panel); border: 1px solid var(--line); border-radius: 12px; padding: 10px 16px; text-align: center; min-width: 90px; }
.metric b { display: block; font-size: 20px; color: var(--accent); }
.metric span { color: var(--dim); font-size: 12px; }
table { width: 100%; border-collapse: collapse; }
th, td { text-align: left; padding: 8px 10px; border-bottom: 1px solid var(--line); }
th { color: var(--dim); font-size: 12px; text-transform: uppercase; }
.news-row { display: flex; justify-content: space-between; gap: 12px; padding: 10px 0; border-bottom: 1px solid var(--line); color: var(--text); text-decoration: none; }
.news-row:hover { color: var(--accent); }
.news-row .src { color: var(--dim); font-size: 12px; white-space: nowrap; }
#squad { margin-top: 24px; }
@media (max-width: 800px) { .cols { grid-template-columns: 1fr; } header { flex-wrap: wrap; } }
```

- [ ] **Step 3: Write js/api.js and js/ui.js**

`wwwroot/js/api.js`:

```js
export async function fetchJson(path) {
  const res = await fetch(path);
  if (res.status === 503) {
    const body = await res.json().catch(() => ({}));
    showBanner(body.reason ?? 'Live data unavailable');
    throw new Error('unavailable');
  }
  if (!res.ok) throw new Error(`HTTP ${res.status}`);
  return res.json();
}

export function showBanner(msg) {
  const b = document.getElementById('banner');
  b.textContent = `⚠ ${msg}`;
  b.hidden = false;
}

export function hideBanner() {
  document.getElementById('banner').hidden = true;
}

export const fmtDate = iso =>
  new Date(iso).toLocaleString([], { dateStyle: 'medium', timeStyle: 'short' });
```

`wwwroot/js/ui.js`:

```js
import { fmtDate } from './api.js';

export function matchRow(f) {
  const played = f.home.goals != null;
  return `<div class="match">
    <span class="side home"><span>${f.home.name}</span><img src="${f.home.flag}" alt=""></span>
    <span class="score ${played ? 'played' : ''}">${played ? `${f.home.goals} – ${f.away.goals}` : 'vs'}</span>
    <span class="side away"><img src="${f.away.flag}" alt=""><span>${f.away.name}</span></span>
    <span class="meta">${f.status === 'NS' ? fmtDate(f.kickoffUtc) : f.status}</span>
  </div>`;
}
```

- [ ] **Step 4: Write js/app.js and the five tab stubs**

`wwwroot/js/app.js`:

```js
import { renderOverview } from './overview.js';
import { renderSchedule } from './schedule.js';
import { renderFriendlies } from './friendlies.js';
import { renderTeams } from './teams.js';
import { renderNews } from './news.js';
import { hideBanner } from './api.js';

const routes = {
  overview: renderOverview,
  schedule: renderSchedule,
  friendlies: renderFriendlies,
  teams: renderTeams,
  news: renderNews,
};

async function navigate() {
  const tab = location.hash.replace('#', '') || 'overview';
  document.querySelectorAll('#tabs a')
    .forEach(a => a.classList.toggle('active', a.hash === `#${tab}`));
  hideBanner();
  const view = document.getElementById('view');
  view.innerHTML = '<p class="loading">Loading…</p>';
  try { await (routes[tab] ?? routes.overview)(view); }
  catch { view.innerHTML = '<p class="empty">No data to show right now.</p>'; }
}

window.addEventListener('hashchange', navigate);
navigate();
```

Each of `overview.js`, `schedule.js`, `friendlies.js`, `teams.js`, `news.js` starts as a stub (same shape, different function name):

```js
export async function renderOverview(el) {
  el.innerHTML = '<p class="empty">Coming soon.</p>';
}
```

(`renderSchedule`, `renderFriendlies`, `renderTeams`, `renderNews` respectively.)

- [ ] **Step 5: Verify manually**

Run: `dotnet run --launch-profile http` → open http://localhost:5124.
Expected: dark header with WC26 brand, 5 tabs switch the view (each shows "Coming soon."), no console errors. Stop the app.

- [ ] **Step 6: Commit**

```bash
git add wwwroot
git commit -m "feat: frontend shell with tabs, theme, API helper"
```

---

### Task 10: Overview tab

**Files:**
- Modify: `wwwroot/js/overview.js` (full replacement)

- [ ] **Step 1: Implement**

```js
import { fetchJson, fmtDate } from './api.js';
import { matchRow } from './ui.js';

export async function renderOverview(el) {
  const [fixtures, news] = await Promise.all([
    fetchJson('/api/fixtures/worldcup').catch(() => null),
    fetchJson('/api/news').catch(() => []),
  ]);

  const next = fixtures?.find(f => f.status === 'NS' && new Date(f.kickoffUtc) > Date.now());
  const today = (fixtures ?? []).filter(f =>
    new Date(f.kickoffUtc).toDateString() === new Date().toDateString());

  el.innerHTML = `
    ${next ? hero(next) : '<section class="hero"><h2>World Cup 2026</h2><p class="label">No upcoming fixture data</p></section>'}
    <div class="cols">
      <section><h3>Today's matches</h3>
        ${today.map(matchRow).join('') || '<p class="empty">No matches today.</p>'}</section>
      <section><h3>Top headlines</h3>
        ${news.slice(0, 5).map(n =>
          `<a class="news-row" href="${n.link}" target="_blank" rel="noopener">${n.title}<span class="src">${n.source}</span></a>`)
          .join('') || '<p class="empty">No news available.</p>'}</section>
    </div>`;

  if (next) startCountdown(el.querySelector('#countdown'), new Date(next.kickoffUtc));
}

function hero(f) {
  return `<section class="hero">
    <p class="label">Next match — ${f.round}</p>
    <div class="hero-teams">
      <span><img src="${f.home.flag}" alt="">${f.home.name}</span><b>vs</b>
      <span><img src="${f.away.flag}" alt="">${f.away.name}</span>
    </div>
    <p>${fmtDate(f.kickoffUtc)} · ${f.venue}</p>
    <div id="countdown"></div>
  </section>`;
}

function startCountdown(node, when) {
  const tick = () => {
    const s = Math.max(0, Math.floor((when - Date.now()) / 1000));
    node.textContent =
      `${Math.floor(s / 86400)}d ${Math.floor(s % 86400 / 3600)}h ${Math.floor(s % 3600 / 60)}m ${s % 60}s`;
  };
  tick();
  setInterval(tick, 1000);
}
```

- [ ] **Step 2: Verify manually**

Run app → Overview shows hero with countdown ticking (with API key) or "live data unavailable" banner + headlines (news works keyless). Stop the app.

- [ ] **Step 3: Commit**

```bash
git add wwwroot/js/overview.js
git commit -m "feat: overview tab with countdown hero, today's matches, headlines"
```

---

### Task 11: Schedule tab

**Files:**
- Modify: `wwwroot/js/schedule.js` (full replacement)

- [ ] **Step 1: Implement**

```js
import { fetchJson } from './api.js';
import { matchRow } from './ui.js';

export async function renderSchedule(el) {
  const [fixtures, teams] = await Promise.all([
    fetchJson('/api/fixtures/worldcup'),
    fetchJson('/api/teams').catch(() => []),
  ]);

  const groupOf = Object.fromEntries(teams.map(t => [t.id, t.group]));
  const groupStage = fixtures.filter(f => f.round.startsWith('Group'));
  const knockout = fixtures.filter(f => !f.round.startsWith('Group'));

  const byGroup = {};
  for (const f of groupStage) (byGroup[groupOf[f.home.id] ?? 'TBC'] ??= []).push(f);
  const rounds = [...new Set(knockout.map(f => f.round))];

  el.innerHTML = `
    <h2>Group stage</h2>
    <div class="group-grid">${Object.keys(byGroup).sort().map(g =>
      `<section class="group"><h3>${g}</h3>${byGroup[g].map(matchRow).join('')}</section>`).join('')
      || '<p class="empty">No group fixtures yet.</p>'}</div>
    <h2>Knockout</h2>
    <div class="bracket">${rounds.map(r =>
      `<div class="round"><h3>${r}</h3>${knockout.filter(f => f.round === r).map(matchRow).join('')}</div>`).join('')
      || '<p class="empty">Knockout bracket not drawn yet.</p>'}</div>`;
}
```

- [ ] **Step 2: Verify manually**

Run app → Schedule shows groups A–L as cards and knockout rounds as horizontal columns. Stop the app.

- [ ] **Step 3: Commit**

```bash
git add wwwroot/js/schedule.js
git commit -m "feat: schedule tab with group stage and knockout bracket"
```

---

### Task 12: Friendlies tab

**Files:**
- Modify: `wwwroot/js/friendlies.js` (full replacement)

- [ ] **Step 1: Implement**

```js
import { fetchJson } from './api.js';
import { matchRow } from './ui.js';

export async function renderFriendlies(el) {
  const [fixtures, teams] = await Promise.all([
    fetchJson('/api/fixtures/friendlies'),
    fetchJson('/api/teams').catch(() => []),
  ]);

  el.innerHTML = `
    <h2>Friendlies</h2>
    <select id="team-filter">
      <option value="">All teams</option>
      ${teams.map(t => `<option value="${t.id}">${t.name}</option>`).join('')}
    </select>
    <div id="friendly-list"></div>`;

  const list = el.querySelector('#friendly-list');
  const draw = id => {
    const fs = id ? fixtures.filter(f => f.home.id == id || f.away.id == id) : fixtures;
    list.innerHTML = fs.map(matchRow).join('') || '<p class="empty">No friendlies found.</p>';
  };
  el.querySelector('#team-filter').addEventListener('change', e => draw(e.target.value));
  draw('');
}
```

- [ ] **Step 2: Verify manually**

Run app → Friendlies lists matches sorted by date; selecting a team filters the list. Stop the app.

- [ ] **Step 3: Commit**

```bash
git add wwwroot/js/friendlies.js
git commit -m "feat: friendlies tab with team filter"
```

---

### Task 13: Teams tab

**Files:**
- Modify: `wwwroot/js/teams.js` (full replacement)

- [ ] **Step 1: Implement**

```js
import { fetchJson } from './api.js';

export async function renderTeams(el) {
  const teams = await fetchJson('/api/teams');

  el.innerHTML = `
    <h2>Teams</h2>
    <div class="team-grid">${teams.map(t =>
      `<button class="team-card" data-id="${t.id}">
        <img src="${t.flag}" alt=""><span>${t.name}</span><small>${t.group}</small>
      </button>`).join('')}</div>
    <div id="squad"></div>`;

  el.querySelectorAll('.team-card').forEach(b =>
    b.addEventListener('click', () => showSquad(b.dataset.id, teams)));
}

async function showSquad(id, teams) {
  const box = document.getElementById('squad');
  box.innerHTML = '<p class="loading">Loading squad…</p>';
  try {
    const { players, metrics } = await fetchJson(`/api/teams/${id}/squad`);
    const team = teams.find(t => t.id == id);
    box.innerHTML = `
      <h3><img src="${team.flag}" alt="" style="height:24px;vertical-align:-4px"> ${team.name} · ${team.group}</h3>
      <div class="metrics">
        ${card('Squad size', metrics.squadSize)}
        ${card('Avg age', metrics.averageAge ?? '—')}
        ${card('Youngest', metrics.youngestAge ?? '—')}
        ${card('Oldest', metrics.oldestAge ?? '—')}
        ${Object.entries(metrics.positionCounts).map(([p, n]) => card(p, n)).join('')}
      </div>
      <table>
        <thead><tr><th>#</th><th>Player</th><th>Position</th><th>Age</th></tr></thead>
        <tbody>${players.map(p =>
          `<tr><td>${p.number ?? ''}</td><td>${p.name}</td><td>${p.position}</td><td>${p.age ?? ''}</td></tr>`).join('')}
        </tbody>
      </table>`;
    box.scrollIntoView({ behavior: 'smooth' });
  } catch {
    box.innerHTML = '<p class="empty">Squad unavailable.</p>';
  }
}

const card = (label, value) =>
  `<div class="metric"><b>${value}</b><span>${label}</span></div>`;
```

- [ ] **Step 2: Verify manually**

Run app → Teams shows the 48-team grid grouped labels; clicking a team loads metric cards + squad table below. Stop the app.

- [ ] **Step 3: Commit**

```bash
git add wwwroot/js/teams.js
git commit -m "feat: teams tab with squad detail and metrics"
```

---

### Task 14: News tab, docs, final verification

**Files:**
- Modify: `wwwroot/js/news.js` (full replacement)
- Modify: `CLAUDE.md` (Architecture section)
- Modify: `docs/superpowers/specs/2026-06-11-worldcup-dashboard-design.md` (metrics amendment)
- Modify: `alexg.http`

- [ ] **Step 1: Implement news tab**

```js
import { fetchJson, fmtDate } from './api.js';

export async function renderNews(el) {
  const news = await fetchJson('/api/news');
  el.innerHTML = `
    <h2>News</h2>
    ${news.map(n =>
      `<a class="news-row" href="${n.link}" target="_blank" rel="noopener">
        <span>${n.title}</span><span class="src">${n.source} · ${fmtDate(n.published)}</span>
      </a>`).join('') || '<p class="empty">No news available.</p>'}`;
}
```

- [ ] **Step 2: Amend spec metrics line**

In `docs/superpowers/specs/2026-06-11-worldcup-dashboard-design.md`, replace the squad endpoint row description `players (name, position, age, caps) + computed metrics (avg age, club spread, caps total)` with `players (name, position, age, number) + computed metrics (squad size, avg age, youngest/oldest, position counts)`, and in the Teams tab bullet replace `metric cards (avg age, total caps, clubs represented, league spread)` with `metric cards (squad size, avg age, age range, position breakdown)`. Add at the bottom of the file:

```markdown
## Amendments

- 2026-06-11: Squad metrics reduced to what API-Football squads provide (no caps or club data on the free request budget): squad size, average age, youngest/oldest, position counts.
```

- [ ] **Step 3: Update CLAUDE.md Architecture section**

Replace the Architecture section content with:

```markdown
## Architecture

ASP.NET Core 8 minimal API serving a vanilla-JS SPA from `wwwroot/`.

- `Program.cs` — DI wiring + static files; routes live in `Endpoints/ApiEndpoints.cs` (`/api/*`).
- `Services/` — `ApiFootballClient` (+`IFootballApi`) for API-Football, `ApiFootballParser` (pure JSON→DTO mapping), `NewsService` (RSS merge), `CachedDataService` (IMemoryCache, stale-while-error).
- `Models/` — DTO records + `SquadMetrics.Compute`.
- `wwwroot/js/` — one ES module per tab (overview, schedule, friendlies, teams, news) + `api.js`/`ui.js` helpers.
- `alexg.Tests/` — xUnit; run with `dotnet test alexg.Tests`. No live HTTP in tests (JSON fixtures in `alexg.Tests/Fixtures/`).

API-Football key goes in `appsettings.Development.json` under `ApiFootball:ApiKey` (free tier; football endpoints return 503 with a reason until set — news works keyless).
```

- [ ] **Step 4: Update alexg.http**

Replace the weather request with:

```
@host = http://localhost:5124

GET {{host}}/api/teams
###
GET {{host}}/api/teams/26/squad
###
GET {{host}}/api/fixtures/worldcup
###
GET {{host}}/api/fixtures/friendlies
###
GET {{host}}/api/news
```

- [ ] **Step 5: Full verification**

Run: `dotnet build alexg.csproj` → Build succeeded.
Run: `dotnet test alexg.Tests` → all tests pass.
Run: `dotnet run --launch-profile http` → all 5 tabs render; without an API key the banner explains football data is unavailable while News still works; with a key, schedule/teams/friendlies populate. Stop the app.

- [ ] **Step 6: Commit**

```bash
git add wwwroot/js/news.js CLAUDE.md docs alexg.http
git commit -m "feat: news tab; docs and spec amendments"
```
