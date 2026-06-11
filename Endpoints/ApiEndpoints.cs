using WorldCup26.Models;
using WorldCup26.Services;

namespace WorldCup26.Endpoints;

public static class ApiEndpoints
{
    public static void MapApiEndpoints(this WebApplication app)
    {
        var api = app.MapGroup("/api");

        api.MapGet("/teams", (CachedDataService cache, FootballDataClient fd) =>
            Guard(() => cache.GetAsync("teams", TimeSpan.FromHours(24), fd.GetTeamsAsync)));

        api.MapGet("/teams/{id:int}/squad", (int id, CachedDataService cache, FootballDataClient fd) =>
            Guard(async () =>
            {
                var players = await cache.GetAsync($"squad:{id}", TimeSpan.FromHours(24), () => fd.GetSquadAsync(id));
                return new SquadResponse(players, SquadMetrics.Compute(players));
            }));

        api.MapGet("/fixtures/worldcup", (CachedDataService cache, FootballDataClient fd) =>
            Guard(() => cache.GetAsync("fixtures:wc", TimeSpan.FromMinutes(15), fd.GetWorldCupFixturesAsync)));

        // Friendlies stay on API-Football: football-data.org's free tier has no friendlies,
        // and API-Football's free plan is limited to 2022-2024 seasons. Works with a paid key;
        // otherwise returns 503 with the provider's reason.
        api.MapGet("/fixtures/friendlies", (CachedDataService cache, ApiFootballClient af) =>
            Guard(() => cache.GetAsync("fixtures:friendlies", TimeSpan.FromMinutes(60), af.GetFriendliesAsync2026)));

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
