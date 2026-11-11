using CoreWCF;
using CoreWCF.Web;
using DeliveryService.Shared;
using System.Net;

namespace OrderServer;

[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall)]
public class OrderService : IOrderContract
{
    private readonly OrderPublisher _publisher;
    private readonly ILogger<OrderService> _logger;

    public OrderService(OrderPublisher publisher, ILogger<OrderService> logger)
    {
        _publisher = publisher;
        _logger = logger;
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
        var order = new DeliveryOrder
        {
            Id = id.ToString(),
            UserAddress = request.UserAddress,
            RestaurantAddress = request.RestaurantAddress,
            Distance = request.Distance,
            Price = request.Price,
            Status = OrderStatus.Pending,
            CreatedAt = DateTime.UtcNow.ToString("o")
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

    public DeliveryOrder AcceptOrder(string id, string followId)
    {
        if (string.IsNullOrWhiteSpace(followId))
        {
            throw Fail(HttpStatusCode.BadRequest, "followId is required.");
        }

        return ChangeStatus(id, OrderStatus.Pending, OrderStatus.Accepted, followId);
    }

    public DeliveryOrder DeliverOrder(string id)
    {
        return ChangeStatus(id, OrderStatus.Accepted, OrderStatus.Delivered, null);
    }

    private DeliveryOrder ChangeStatus(string id, string expectedStatus, string newStatus, string? followId)
    {
        Guid guid = ParseId(id);
        UpdateResult result = OrderStore.ChangeStatus(guid, expectedStatus, newStatus, followId, out DeliveryOrder? order);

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
