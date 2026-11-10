using CoreWCF;
using CoreWCF.Web;
using DeliveryService.Shared;
using System.Net;

namespace TrackingServer;

[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall)]
public class TrackingService : ITrackingContract
{
    private readonly TrackingPublisher _publisher;
    private readonly ILogger<TrackingService> _logger;

    public TrackingService(TrackingPublisher publisher, ILogger<TrackingService> logger)
    {
        _publisher = publisher;
        _logger = logger;
    }

    public DeliveryTracking StartTracking(StartTrackingRequest request)
    {
        if (request == null || !Guid.TryParse(request.OrderId, out Guid orderId))
        {
            throw Fail(HttpStatusCode.BadRequest, "orderId is required and must be a valid order id.");
        }

        Guid followId = Guid.NewGuid();
        string now = DateTime.UtcNow.ToString("o");
        var tracking = new DeliveryTracking
        {
            FollowId = followId.ToString(),
            OrderId = orderId.ToString(),
            Status = TrackingStatus.InProgress,
            StartedAt = now,
            UpdatedAt = now
        };

        if (!TrackingStore.TryAdd(followId, tracking))
        {
            throw Fail(HttpStatusCode.Conflict, $"Order '{tracking.OrderId}' is already being tracked.");
        }

        _logger.LogInformation("Tracking {FollowId} started for order {OrderId}", tracking.FollowId, tracking.OrderId);
        _publisher.Publish(tracking);
        return tracking;
    }

    public DeliveryTracking GetTracking(string followId)
    {
        Guid id = ParseId(followId);
        return TrackingStore.GetById(id)
            ?? throw Fail(HttpStatusCode.NotFound, $"Tracking '{followId}' not found.");
    }

    public DeliveryTracking UpdatePosition(string followId, Position position)
    {
        if (position == null
            || position.Latitude is not (>= -90 and <= 90)
            || position.Longitude is not (>= -180 and <= 180))
        {
            throw Fail(HttpStatusCode.BadRequest, "lat must be between -90 and 90 and long between -180 and 180.");
        }

        DeliveryTracking tracking = ApplyUpdate(followId, t => t.Position = position);
        _logger.LogInformation("Tracking {FollowId} at ({Lat}, {Long})", tracking.FollowId, position.Latitude, position.Longitude);
        _publisher.Publish(tracking);
        return tracking;
    }

    public DeliveryTracking CompleteTracking(string followId)
    {
        DeliveryTracking tracking = ApplyUpdate(followId, t => t.Status = TrackingStatus.Completed);
        _logger.LogInformation("Tracking {FollowId} completed", tracking.FollowId);
        _publisher.Publish(tracking);
        return tracking;
    }

    private DeliveryTracking ApplyUpdate(string followId, Action<DeliveryTracking> change)
    {
        Guid id = ParseId(followId);
        UpdateResult result = TrackingStore.Update(id, change, out DeliveryTracking? tracking);

        if (result == UpdateResult.NotFound || tracking == null)
        {
            throw Fail(HttpStatusCode.NotFound, $"Tracking '{followId}' not found.");
        }

        if (result == UpdateResult.AlreadyCompleted)
        {
            throw Fail(HttpStatusCode.Conflict, $"Tracking '{followId}' is already {TrackingStatus.Completed}.");
        }

        return tracking;
    }

    private Guid ParseId(string followId)
    {
        if (!Guid.TryParse(followId, out Guid id))
        {
            throw Fail(HttpStatusCode.BadRequest, $"'{followId}' is not a valid followId.");
        }

        return id;
    }

    private WebFaultException<string> Fail(HttpStatusCode code, string message)
    {
        _logger.LogWarning("{Code} {Message}", (int)code, message);
        return new WebFaultException<string>(message, code);
    }
}
