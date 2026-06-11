using WorldCup26.Models;
using WorldCup26.Services;

namespace WorldCup26.Endpoints;

public static class ApiEndpoints
{
    public static void MapApiEndpoints(this WebApplication app)
    {
        var api = app.MapGroup("/api");

        api.MapGet("/teams", (CachedDataService cache, ApiFootballClient fb) =>
            Guard(() => cache.GetAsync("teams", TimeSpan.FromHours(24), fb.GetTeamsAsync)));

        api.MapGet("/teams/{id:int}/squad", (int id, CachedDataService cache, ApiFootballClient fb) =>
            Guard(async () =>
            {
                var players = await cache.GetAsync($"squad:{id}", TimeSpan.FromHours(24), () => fb.GetSquadAsync(id));
                return new SquadResponse(players, SquadMetrics.Compute(players));
            }));

        api.MapGet("/fixtures/worldcup", (CachedDataService cache, ApiFootballClient fb) =>
            Guard(() => cache.GetAsync("fixtures:wc", TimeSpan.FromMinutes(15), fb.GetWorldCupFixturesAsync)));

        api.MapGet("/fixtures/friendlies", (CachedDataService cache, ApiFootballClient fb) =>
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
