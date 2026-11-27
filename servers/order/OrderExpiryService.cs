using DeliveryService.Shared;
using System.Globalization;

namespace OrderServer;

public class OrderExpiryService : BackgroundService
{
    private readonly OrderPublisher _publisher;
    private readonly ILogger<OrderExpiryService> _logger;
    private readonly TimeSpan _interval;
    private readonly TimeSpan _margin;

    public OrderExpiryService(OrderPublisher publisher, IConfiguration config, ILogger<OrderExpiryService> logger)
    {
        _publisher = publisher;
        _logger = logger;
        _interval = TimeSpan.FromSeconds(config.GetValue("Jobs:ExpiryCheckSeconds", 30));
        _margin = TimeSpan.FromMinutes(config.GetValue("Jobs:ExpireAfterMinutes", 30));

        if (_interval <= TimeSpan.Zero || _margin < TimeSpan.Zero)
        {
            throw new InvalidOperationException("Jobs:ExpiryCheckSeconds must be positive and Jobs:ExpireAfterMinutes cannot be negative.");
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(_interval);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            ExpirePendingJobs(DateTime.UtcNow);
        }
    }

    public void ExpirePendingJobs(DateTime nowUtc)
    {
        foreach (DeliveryOrder job in OrderStore.GetAll(OrderStatus.Pending))
        {
            if (job.DeliverBy == null
                || DateTime.Parse(job.DeliverBy, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind).ToUniversalTime() + _margin > nowUtc)
            {
                continue;
            }

            Guid id = Guid.Parse(job.Id);
            UpdateResult result = OrderStore.ChangeStatus(id, OrderStatus.Pending, OrderStatus.Failed, o =>
            {
                o.FailureReason = FailureReason.NoCourier;
                o.FailedAt = nowUtc.ToString("o");
            }, out DeliveryOrder? expired);

            if (result != UpdateResult.Updated || expired == null)
            {
                continue;
            }

            _logger.LogWarning("Order {Id} expired: no courier took it before {DeliverBy} + {Margin} min", expired.Id, expired.DeliverBy, _margin.TotalMinutes);
            _publisher.PublishExpired(expired);
            OrderStore.MarkTopicForCleanup(id);
        }
    }
}
