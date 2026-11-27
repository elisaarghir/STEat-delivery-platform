using System.Collections.Concurrent;

namespace CacheServer;

public class CacheEntry
{
    public required object Value { get; init; }
    public required DateTime ExpiresAtUtc { get; init; }

    public bool IsExpired(DateTime nowUtc) => nowUtc >= ExpiresAtUtc;
}

// Static like the other stores of the repo: the service is created for every call (PerCall).
// Read by the request threads, cleaned by CacheCleanupService: hence the concurrent collections.
public static class CacheStore
{
    private static readonly ConcurrentDictionary<string, CacheEntry> Entries = new();

    // Calls to the external API that are running right now, one per key.
    // If 10 requests ask for the same missing key at the same time, only one calls the API.
    private static readonly ConcurrentDictionary<string, Lazy<Task<object>>> InFlight = new();

    private static long _hits;
    private static long _misses;
    private static long _expiredRemoved;

    // Used by the tests to control time; DateTime.UtcNow otherwise.
    public static Func<DateTime> Clock { get; set; } = () => DateTime.UtcNow;

    public static bool TryGet<T>(string key, out T? value)
    {
        if (Entries.TryGetValue(key, out CacheEntry? entry))
        {
            // The expiry is checked here too: the cleaner only runs every N seconds,
            // an expired entry must never be served in between.
            if (!entry.IsExpired(Clock()) && entry.Value is T typed)
            {
                value = typed;
                return true;
            }

            Entries.TryRemove(KeyValuePair.Create(key, entry));
        }

        value = default;
        return false;
    }

    public static void Set(string key, object value, TimeSpan ttl)
    {
        Entries[key] = new CacheEntry { Value = value, ExpiresAtUtc = Clock() + ttl };
    }

    /// <summary>
    /// Returns the cached value, or runs <paramref name="fetch"/> (the external API call),
    /// stores its result for <paramref name="ttl"/> and returns it.
    /// A failed fetch is not cached: the next request tries again.
    /// </summary>
    public static async Task<(T Value, bool Hit)> GetOrFetchAsync<T>(string key, TimeSpan ttl, Func<Task<T>> fetch)
        where T : class
    {
        if (TryGet(key, out T? cached) && cached is not null)
        {
            Interlocked.Increment(ref _hits);
            return (cached, true);
        }

        var mine = new Lazy<Task<object>>(async () =>
        {
            // Another request may have filled the cache between our TryGet and now.
            if (TryGet(key, out T? justStored) && justStored is not null)
            {
                return justStored;
            }

            T fresh = await fetch();
            Set(key, fresh, ttl);
            return fresh;
        });

        var lazy = InFlight.GetOrAdd(key, mine);
        bool startedByMe = ReferenceEquals(lazy, mine);

        try
        {
            T value = (T)await lazy.Value;

            // The request that called the API is a miss, the ones that waited for it are hits.
            if (startedByMe)
            {
                Interlocked.Increment(ref _misses);
            }
            else
            {
                Interlocked.Increment(ref _hits);
            }

            return (value, !startedByMe);
        }
        finally
        {
            // Only removes this exact call (not a newer one started after it).
            InFlight.TryRemove(KeyValuePair.Create(key, lazy));
        }
    }

    public static int RemoveExpired()
    {
        DateTime now = Clock();
        int removed = 0;

        foreach (var pair in Entries)
        {
            if (pair.Value.IsExpired(now) && Entries.TryRemove(pair))
            {
                removed++;
            }
        }

        Interlocked.Add(ref _expiredRemoved, removed);
        return removed;
    }

    public static int Clear()
    {
        int count = Entries.Count;
        Entries.Clear();
        return count;
    }

    public static int Count => Entries.Count;

    public static int CountByPrefix(string prefix) => Entries.Keys.Count(k => k.StartsWith(prefix, StringComparison.Ordinal));

    public static long Hits => Interlocked.Read(ref _hits);
    public static long Misses => Interlocked.Read(ref _misses);
    public static long ExpiredRemoved => Interlocked.Read(ref _expiredRemoved);

    public static void ResetCounters()
    {
        Interlocked.Exchange(ref _hits, 0);
        Interlocked.Exchange(ref _misses, 0);
        Interlocked.Exchange(ref _expiredRemoved, 0);
    }
}
