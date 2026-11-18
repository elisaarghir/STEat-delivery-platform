namespace CacheServer;

// Second thread of the server: every Cache:CleanupIntervalSeconds, removes the expired entries
// so the memory does not grow forever. (Reads also check the expiry, so an expired entry
// is never served even between two passes.)
public class CacheCleanupService : BackgroundService
{
    private readonly ILogger<CacheCleanupService> _logger;
    private readonly TimeSpan _interval;

    public CacheCleanupService(CacheSettings settings, ILogger<CacheCleanupService> logger)
    {
        _logger = logger;
        _interval = settings.CleanupInterval;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("[Cleanup] Running every {Interval} s", _interval.TotalSeconds);
        using var timer = new PeriodicTimer(_interval);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            int removed = CacheStore.RemoveExpired();
            if (removed > 0)
            {
                _logger.LogInformation("[Cleanup] Removed {Removed} expired entries, {Left} left", removed, CacheStore.Count);
            }
        }
    }
}
