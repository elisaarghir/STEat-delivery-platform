namespace tracking;

public class TrackingCleanupService : BackgroundService
{
    private readonly ILogger<TrackingCleanupService> _logger;
    private readonly TimeSpan _interval;
    private readonly TimeSpan _retention;

    public TrackingCleanupService(IConfiguration config, ILogger<TrackingCleanupService> logger)
    {
        _logger = logger;
        _interval = TimeSpan.FromSeconds(config.GetValue("Cleanup:IntervalSeconds", 60));
        _retention = TimeSpan.FromMinutes(config.GetValue("Cleanup:RetentionMinutes", 10));

        if (_interval <= TimeSpan.Zero || _retention < TimeSpan.Zero)
        {
            throw new InvalidOperationException("Cleanup:IntervalSeconds must be positive and Cleanup:RetentionMinutes cannot be negative.");
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(_interval);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            int removed = TrackingStore.RemoveCompletedBefore(DateTime.UtcNow - _retention);
            if (removed > 0)
            {
                _logger.LogInformation("Cleanup removed {Count} completed tracking(s)", removed);
            }
        }
    }
}
