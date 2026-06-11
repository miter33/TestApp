using System.Xml.Linq;
using WorldCup26.Models;

namespace WorldCup26.Services;

public class NewsService(IHttpClientFactory httpFactory)
{
    private static readonly (string Source, string Url)[] Feeds =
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

    private static IReadOnlyList<NewsItemDto> ParseRss(string xml, string source) =>
        XDocument.Parse(xml).Descendants("item")
            .Select(i => new NewsItemDto(
                ((string?)i.Element("title") ?? "").Trim(),
                (string?)i.Element("link") ?? "",
                source,
                DateTimeOffset.TryParse((string?)i.Element("pubDate"), out var d) ? d : DateTimeOffset.MinValue))
            .Where(n => n.Title.Length > 0)
            .ToList();

    private static IReadOnlyList<NewsItemDto> Merge(IEnumerable<IReadOnlyList<NewsItemDto>> feeds) =>
        feeds.SelectMany(f => f)
            .GroupBy(n => n.Title)
            .Select(g => g.First())
            .OrderByDescending(n => n.Published)
            .ToList();
}
