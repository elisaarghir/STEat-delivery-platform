using CoreWCF;
using CoreWCF.Web;
using DeliveryService.Shared;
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

        var details = new JobDetails
        {
            Order = job,
            RouteToRestaurant = toRestaurant.Legs,
            RouteToClient = toClient.Legs,
            MinutesToRestaurant = (int)Math.Ceiling(toRestaurant.TotalSeconds / 60),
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

        DateTime time = DateTime.UtcNow.AddSeconds(toRestaurant.TotalSeconds);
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
            DeliverBy = now.AddMinutes(request.EstimatedDeliveryMinutes).ToString("o")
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
        if (normalized is not (OrderStatus.Pending or OrderStatus.Accepted or OrderStatus.Delivered))
        {
            throw Fail(HttpStatusCode.BadRequest,
                $"status must be {OrderStatus.Pending}, {OrderStatus.Accepted} or {OrderStatus.Delivered}.");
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

        await _couriers.AssignOrderAsync(courierId, current.Id);

        DeliveryOrder order;
        try
        {
            order = ChangeStatus(guid, OrderStatus.Pending, OrderStatus.Accepted, o => o.CourierId = courierId);
        }
        catch
        {
            await ReleaseCourierAsync(courierId, current.Id);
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
                OrderStore.ChangeStatus(guid, OrderStatus.Delivered, OrderStatus.Accepted, o => o.DeliveredAt = null, out _);
                throw;
            }
        }

        if (order.CourierId != null)
        {
            await ReleaseCourierAsync(order.CourierId, order.Id);
        }

        _publisher.PublishDelivered(order);
        OrderStore.MarkTopicForCleanup(guid);
        return order;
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
