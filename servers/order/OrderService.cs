using CoreWCF;
using CoreWCF.Web;
using DeliveryService.Shared;
using System.Globalization;
using System.Net;

namespace OrderServer;

[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall)]
public class OrderService : IOrderContract
{
    private readonly OrderPublisher _publisher;
    private readonly CourierClient _couriers;
    private readonly TrackingClient _tracking;
    private readonly ItineraryClient _itinerary;
    private readonly ILogger<OrderService> _logger;
    private readonly int _maxOrdersPerCourier;
    private const int SimulatedDeliverySeconds = 5;

    public OrderService(OrderPublisher publisher, CourierClient couriers, TrackingClient tracking, ItineraryClient itinerary,
                        IConfiguration config, ILogger<OrderService> logger)
    {
        _publisher = publisher;
        _couriers = couriers;
        _tracking = tracking;
        _itinerary = itinerary;
        _logger = logger;
        _maxOrdersPerCourier = config.GetValue("Jobs:MaxOrdersPerCourier", 3);
    }

    public async Task<JobDetails> GetJobDetails(string id, string courierId, double lat, double @long)
    {
        DeliveryOrder job = OrderStore.GetById(ParseId(id))
            ?? throw Fail(HttpStatusCode.NotFound, $"Order '{id}' not found.");
        Courier courier = await _couriers.GetCourierAsync(courierId);

        Route toRestaurant = await _itinerary.GetRouteAsync(new Position(lat, @long), job.RestaurantLocation!);
        Route toClient = await _itinerary.GetRouteAsync(job.RestaurantLocation!, job.UserLocation!);

        DateTime pickupAt = ParseTime(job.DeliverBy!).AddSeconds(-toClient.TotalSeconds);

        var details = new JobDetails
        {
            Order = job,
            RouteToRestaurant = toRestaurant.Legs,
            RouteToClient = toClient.Legs,
            MinutesToRestaurant = (int)Math.Ceiling(toRestaurant.TotalSeconds / 60),
            PickupAt = pickupAt.ToString("o"),
            OtherJobsAtRestaurant = OrderStore.GetAll(OrderStatus.Pending)
                .Where(o => o.Id != job.Id && o.RestaurantAddress == job.RestaurantAddress)
                .Select(o => o.Id)
                .ToList()
        };

        if (courier.CurrentOrderIds.Count >= _maxOrdersPerCourier)
        {
            details.Reason = $"The courier already has {courier.CurrentOrderIds.Count} orders.";
            return details;
        }

        var stops = courier.CurrentOrderIds
            .Select(orderId => OrderStore.GetById(Guid.Parse(orderId)))
            .Where(o => o != null)
            .Append(job)
            .OrderBy(o => DateTime.Parse(o!.DeliverBy!, null, System.Globalization.DateTimeStyles.RoundtripKind))
            .ToList();

        DateTime arrivalAtRestaurant = DateTime.UtcNow.AddSeconds(toRestaurant.TotalSeconds);
        DateTime time = arrivalAtRestaurant > pickupAt ? arrivalAtRestaurant : pickupAt;
        Address from = job.RestaurantLocation!;
        foreach (DeliveryOrder stop in stops!)
        {
            Route leg = stop.Id == job.Id && from == job.RestaurantLocation ? toClient : await _itinerary.GetRouteAsync(from, stop.UserLocation!);
            time = time.AddSeconds(leg.TotalSeconds);
            DateTime deliverBy = DateTime.Parse(stop.DeliverBy!, null, System.Globalization.DateTimeStyles.RoundtripKind);
            if (time > deliverBy)
            {
                details.Reason = $"Order '{stop.Id}' would be {(int)Math.Ceiling((time - deliverBy).TotalMinutes)} min late.";
                return details;
            }
            from = stop.UserLocation!;
        }

        details.CanAccept = true;
        details.Reason = $"All {stops.Count} deliveries arrive on time.";
        return details;
    }

    public DeliveryOrder CreateOrder(NewOrderRequest request)
    {
        if (request == null
            || string.IsNullOrWhiteSpace(request.UserAddress)
            || string.IsNullOrWhiteSpace(request.RestaurantAddress))
        {
            throw Fail(HttpStatusCode.BadRequest, "userAddress and restaurantAddress are required.");
        }

        if (request.Distance < 0 || request.Price < 0)
        {
            throw Fail(HttpStatusCode.BadRequest, "distance and price cannot be negative.");
        }

        Guid id = Guid.NewGuid();
        DateTime now = DateTime.UtcNow;
        var order = new DeliveryOrder
        {
            Id = id.ToString(),
            UserAddress = request.UserAddress,
            RestaurantAddress = request.RestaurantAddress,
            Distance = request.Distance,
            Price = request.Price,
            Status = OrderStatus.Pending,
            CreatedAt = now.ToString("o"),
            RestaurantLocation = request.RestaurantLocation,
            UserLocation = request.UserLocation,
            DeliverBy = RequestedOrEstimated(request, now).ToString("o")
        };

        OrderStore.Save(id, order);
        _logger.LogInformation("Order {Id} created: {Restaurant} -> {User}, price {Price}",
            order.Id, order.RestaurantAddress, order.UserAddress, order.Price);
        _publisher.PublishNewJob(order);

        return order;
    }

    public DeliveryOrder GetOrder(string id)
    {
        Guid guid = ParseId(id);
        return OrderStore.GetById(guid)
            ?? throw Fail(HttpStatusCode.NotFound, $"Order '{id}' not found.");
    }

    public List<DeliveryOrder> GetOrders(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
        {
            return OrderStore.GetAll(null);
        }

        string normalized = status.Trim().ToUpperInvariant();
        if (normalized is not (OrderStatus.Pending or OrderStatus.Accepted or OrderStatus.Delivered or OrderStatus.Failed))
        {
            throw Fail(HttpStatusCode.BadRequest,
                $"status must be {OrderStatus.Pending}, {OrderStatus.Accepted}, {OrderStatus.Delivered} or {OrderStatus.Failed}.");
        }

        return OrderStore.GetAll(normalized);
    }

    public async Task<DeliveryOrder> AcceptOrder(string id, AcceptOrderRequest request)
    {
        Guid guid = ParseId(id);
        if (request == null || !Guid.TryParse(request.CourierId, out Guid courierGuid))
        {
            throw Fail(HttpStatusCode.BadRequest, "courierId is required and must be a valid courier id.");
        }

        string courierId = courierGuid.ToString();
        DeliveryOrder current = OrderStore.GetById(guid)
            ?? throw Fail(HttpStatusCode.NotFound, $"Order '{id}' not found.");
        if (current.Status != OrderStatus.Pending)
        {
            throw Fail(HttpStatusCode.Conflict, $"Order '{id}' is {current.Status}, it can no longer be accepted.");
        }

        JobDetails details = await GetJobDetails(id, courierId, request.Lat, request.Long);
        if (!details.CanAccept)
        {
            throw Fail(HttpStatusCode.Conflict, details.Reason);
        }

        return await StartTrackingAsync(guid, current.Id, courierId);
    }

    public async Task<DeliveryOrder> RunDemoDelivery(string id, string readyAt)
    {
        if (!DateTimeOffset.TryParse(readyAt, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var pickupAt)
            || pickupAt > DateTimeOffset.UtcNow.AddMinutes(1))
        {
            throw Fail(HttpStatusCode.BadRequest, "The demo needs a valid preparation end time.");
        }

        Guid guid = ParseId(id);
        var job = GetOrder(id);
        if (job.Status != OrderStatus.Pending)
        {
            throw Fail(HttpStatusCode.Conflict, "Select a pending delivery for the demo.");
        }

        var courier = new DemoCourier(_couriers, _tracking);
        var route = await _itinerary.GetRouteAsync(job.RestaurantLocation!, job.UserLocation!);
        var positions = DemoCourier.GetPositions(route);
        if (positions.Count < 2)
        {
            throw Fail(HttpStatusCode.BadGateway, "The demo needs a valid delivery route.");
        }

        string courierId = await courier.GetCourierIdAsync();
        TimeSpan preparationRemaining = pickupAt - DateTimeOffset.UtcNow;
        if (preparationRemaining > TimeSpan.Zero)
        {
            await Task.Delay(preparationRemaining);
        }
        var order = await StartTrackingAsync(guid, job.Id, courierId);
        try
        {
            await courier.FollowRouteAsync(order.FollowId!, positions, SimulatedDeliverySeconds);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "The demo delivery {Id} failed.", id);
            await FailOrder(id, new FailOrderRequest { Reason = FailureReason.DeliveryPointUnreachable });
            throw;
        }
        return await DeliverOrder(id);
    }

    private async Task<DeliveryOrder> StartTrackingAsync(Guid guid, string orderId, string courierId)
    {
        await _couriers.AssignOrderAsync(courierId, orderId);

        DeliveryOrder order;
        try
        {
            order = ChangeStatus(guid, OrderStatus.Pending, OrderStatus.Accepted, o => o.CourierId = courierId);
        }
        catch
        {
            await ReleaseCourierAsync(courierId, orderId);
            throw;
        }

        DeliveryTracking tracking;
        try
        {
            tracking = await _tracking.StartTrackingAsync(order.Id);
        }
        catch
        {
            OrderStore.ChangeStatus(guid, OrderStatus.Accepted, OrderStatus.Pending, o => o.CourierId = null, out _);
            await ReleaseCourierAsync(courierId, order.Id);
            throw;
        }

        order = OrderStore.Update(guid, o => o.FollowId = tracking.FollowId);
        _logger.LogInformation("Order {Id} accepted by courier {CourierId}, followId {FollowId}", order.Id, courierId, tracking.FollowId);
        _publisher.PublishJobAccepted(order);
        return order;
    }

    public async Task<DeliveryOrder> DeliverOrder(string id)
    {
        Guid guid = ParseId(id);
        DeliveryOrder order = ChangeStatus(guid, OrderStatus.Accepted, OrderStatus.Delivered,
            o => o.DeliveredAt = DateTime.UtcNow.ToString("o"));

        await FinishAsync(guid, order, OrderStatus.Delivered, o => o.DeliveredAt = null);
        _publisher.PublishDelivered(order);
        OrderStore.MarkTopicForCleanup(guid);
        return order;
    }

    public async Task<DeliveryOrder> FailOrder(string id, FailOrderRequest request)
    {
        Guid guid = ParseId(id);
        string reason = request?.Reason?.Trim().ToUpperInvariant() ?? "";
        if (!FailureReason.All.Contains(reason))
        {
            throw Fail(HttpStatusCode.BadRequest, $"reason must be {string.Join(" or ", FailureReason.All)}.");
        }

        DeliveryOrder order = ChangeStatus(guid, OrderStatus.Accepted, OrderStatus.Failed, o =>
        {
            o.FailureReason = reason;
            o.FailedAt = DateTime.UtcNow.ToString("o");
        });

        await FinishAsync(guid, order, OrderStatus.Failed, o =>
        {
            o.FailureReason = null;
            o.FailedAt = null;
        });
        _logger.LogInformation("Order {Id} failed: {Reason}", order.Id, reason);
        _publisher.PublishFailed(order);
        OrderStore.MarkTopicForCleanup(guid);
        return order;
    }

    private async Task FinishAsync(Guid guid, DeliveryOrder order, string finalStatus, Action<DeliveryOrder> undo)
    {
        if (order.FollowId != null)
        {
            try
            {
                await _tracking.CompleteTrackingAsync(order.FollowId);
            }
            catch (WebFaultException<string> ex) when (ex.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Conflict)
            {
                _logger.LogWarning("Tracking {FollowId} could not be completed: {Reason}", order.FollowId, ex.Detail);
            }
            catch
            {
                OrderStore.ChangeStatus(guid, finalStatus, OrderStatus.Accepted, undo, out _);
                throw;
            }
        }

        if (order.CourierId != null)
        {
            await ReleaseCourierAsync(order.CourierId, order.Id);
        }
    }

    private async Task ReleaseCourierAsync(string courierId, string orderId)
    {
        try
        {
            await _couriers.ReleaseOrderAsync(courierId, orderId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not release order {OrderId} from courier {CourierId}", orderId, courierId);
        }
    }

    private DeliveryOrder ChangeStatus(Guid id, string expectedStatus, string newStatus, Action<DeliveryOrder>? change)
    {
        UpdateResult result = OrderStore.ChangeStatus(id, expectedStatus, newStatus, change, out DeliveryOrder? order);

        if (result == UpdateResult.NotFound || order == null)
        {
            throw Fail(HttpStatusCode.NotFound, $"Order '{id}' not found.");
        }

        if (result == UpdateResult.InvalidTransition)
        {
            throw Fail(HttpStatusCode.Conflict,
                $"Order '{id}' is {order.Status}, it must be {expectedStatus} to become {newStatus}.");
        }

        _logger.LogInformation("Order {Id}: {Old} -> {New}", order.Id, expectedStatus, newStatus);
        return order;
    }

    private static DateTime RequestedOrEstimated(NewOrderRequest request, DateTime now)
    {
        if (!string.IsNullOrWhiteSpace(request.RequestedDeliveryTime)
            && DateTimeOffset.TryParse(request.RequestedDeliveryTime, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out var requested))
        {
            return requested.UtcDateTime;
        }
        return now.AddMinutes(request.EstimatedDeliveryMinutes);
    }

    private static DateTime ParseTime(string value) =>
        DateTime.Parse(value, null, System.Globalization.DateTimeStyles.RoundtripKind).ToUniversalTime();

    private Guid ParseId(string id)
    {
        if (!Guid.TryParse(id, out Guid guid))
        {
            throw Fail(HttpStatusCode.BadRequest, $"'{id}' is not a valid order id.");
        }

        return guid;
    }

    private WebFaultException<string> Fail(HttpStatusCode code, string message)
    {
        _logger.LogWarning("{Code} {Message}", (int)code, message);
        return new WebFaultException<string>(message, code);
    }
}
