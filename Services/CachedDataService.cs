using Microsoft.Extensions.Caching.Memory;

namespace WorldCup26.Services;

public class CachedDataService(IMemoryCache cache)
{
    private sealed record Entry(object Value, DateTimeOffset FreshUntil);

    public async Task<T> GetAsync<T>(string key, TimeSpan ttl, Func<Task<T>> factory)
    {
        var entry = cache.Get<Entry>(key);
        if (entry is not null && DateTimeOffset.UtcNow < entry.FreshUntil)
            return (T)entry.Value;
        try
        {
            var value = await factory();
            cache.Set(key, new Entry(value!, DateTimeOffset.UtcNow + ttl));
            return value;
        }
        catch when (entry is not null)
        {
            return (T)entry.Value; // stale-while-error: serve old data if refresh fails
        }
    }
}
