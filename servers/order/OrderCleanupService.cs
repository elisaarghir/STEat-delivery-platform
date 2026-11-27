namespace OrderServer;

public class OrderCleanupService : BackgroundService
{
    private readonly OrderPublisher _publisher;
    private readonly ILogger<OrderCleanupService> _logger;
    private readonly TimeSpan _interval;
    private readonly TimeSpan _retention;

    public OrderCleanupService(OrderPublisher publisher, IConfiguration config, ILogger<OrderCleanupService> logger)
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
        await Task.Yield();
        using var timer = new PeriodicTimer(_interval);

        do
        {
            foreach (string orderId in OrderStore.GetTopicsDeliveredBefore(DateTime.UtcNow - _retention))
            {
                bool topicDeleted = _publisher.DeleteOrderTopic(orderId);
                if (topicDeleted) OrderStore.MarkTopicCleaned(orderId);
                _logger.LogInformation("Cleanup of order {OrderId}, topic deleted: {TopicDeleted}", orderId, topicDeleted);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
