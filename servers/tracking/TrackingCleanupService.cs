namespace TrackingServer;

public class TrackingCleanupService : BackgroundService
{
    private readonly TrackingPublisher _publisher;
    private readonly ILogger<TrackingCleanupService> _logger;
    private readonly TimeSpan _interval;
    private readonly TimeSpan _retention;

    public TrackingCleanupService(TrackingPublisher publisher, IConfiguration config, ILogger<TrackingCleanupService> logger)
    {
        _publisher = publisher;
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
            List<string> removed = TrackingStore.RemoveCompletedBefore(DateTime.UtcNow - _retention);
            foreach (string followId in removed)
            {
                bool topicDeleted = _publisher.DeleteTopic(followId);
                _logger.LogInformation("Cleanup removed tracking {FollowId}, topic deleted: {TopicDeleted}", followId, topicDeleted);
            }
        }
    }
}
