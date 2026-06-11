# World Cup 2026 Dashboard — Design Spec

Date: 2026-06-11
Status: Approved (layout and scope chosen via visual companion session)

## Goal

A single-page dashboard for the 2026 FIFA World Cup (June 11 – July 19, 2026, USA/Canada/Mexico): tournament schedule, participants' friendly matches, news headlines, and team/squad metrics for all 48 qualified nations.

## Decisions (user-selected)

- **Data source:** Live football API — API-Football (v3.football.api-sports.io), free tier, key configured in `appsettings.Development.json`. News via public RSS (BBC Sport football, ESPN soccer) — no key.
- **Frontend:** Vanilla JS/HTML/CSS SPA in `wwwroot`, served as static files by the existing ASP.NET Core 8 app. No Node toolchain.
- **Layout:** Tabbed dashboard (Layout A) — top tab bar: Overview · Schedule · Friendlies · Teams · News.
- **Scope (v1):** all four features — friendlies board, WC schedule + bracket, news feed, team/squad metrics.

## Architecture

Single project (`alexg.csproj`), minimal API style per CLAUDE.md. New code organized as:

- `Services/ApiFootballClient.cs` — typed HttpClient for API-Football; maps raw JSON to internal DTOs.
- `Services/NewsService.cs` — fetches and merges RSS feeds, newest-first.
- `Services/CachedDataService.cs` — wraps both behind `IMemoryCache`; all endpoints read through it.
- `Endpoints/` — extension methods registering `/api/*` routes (keeps `Program.cs` small).
- `wwwroot/` — `index.html`, `css/app.css`, `js/` (one module per tab + shared API helper).

### API endpoints

| Route | Returns | Cache TTL |
|---|---|---|
| `GET /api/teams` | 48 qualified teams, group assignments, flags | 24 h |
| `GET /api/teams/{id}/squad` | players (name, position, age, caps) + computed metrics (avg age, club spread, caps total) | 24 h |
| `GET /api/fixtures/worldcup` | full WC schedule: group fixtures + knockout bracket, scores when played | 15 min |
| `GET /api/fixtures/friendlies` | participants' friendlies (last ~6 months + upcoming) | 60 min |
| `GET /api/news` | merged headlines: title, source, link, published date | 15 min |

API-Football specifics: World Cup = league id 1, season 2026; international friendlies = league id 10. Free tier is 100 requests/day, 10/min — the cache layer makes this sufficient.

### Frontend tabs

1. **Overview** — next-match countdown hero, today's matches, top 5 headlines.
2. **Schedule** — group-stage tables and fixtures by group; knockout bracket view.
3. **Friendlies** — table of friendlies, filterable by team, recent results + upcoming.
4. **Teams** — 48-team flag grid → team detail: squad table + metric cards (avg age, total caps, clubs represented, league spread).
5. **News** — full merged headline list with source and timestamp.

## Error handling

- Missing/invalid API key or rate-limit (429): endpoints return `503` with a JSON reason; UI shows a dismissible "live data unavailable" banner and renders whatever cached data exists. Never a broken page.
- One RSS feed failing: serve the other; both failing: `503` reason as above.
- Stale-while-error: cache entries are kept past TTL and served if a refresh fails.

## Testing

xUnit test project (`alexg.Tests`) covering:

- API-Football JSON → DTO mapping, using saved response fixtures (no live HTTP in tests).
- Cache behavior: TTL respected, stale-served-on-error path.
- News merge: ordering, dedup, single-feed-failure degradation.

## Out of scope (v1)

- User accounts, favorites, notifications.
- Historical World Cups, player photos, live in-match minute-by-minute updates.
- Persistence beyond in-memory cache.
