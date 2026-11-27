using DeliveryService.Shared;

namespace OrderServer;

public class CourierClient : JsonServiceClient
{
    public CourierClient(HttpClient http) : base(http, "Courier")
    {
    }

    public Task<Courier> GetCourierAsync(string courierId)
    {
        return GetAsync<Courier>($"couriers/{courierId}");
    }

    public Task<List<Courier>> GetCouriersAsync() => GetAsync<List<Courier>>("couriers");

    public Task<Courier> CreateCourierAsync(CourierDetails details) =>
        PostAsync<Courier>("couriers", details);

    public Task<Courier> MakeAvailableAsync(string courierId) =>
        PostAsync<Courier>($"couriers/{courierId}/availability", new AvailabilityRequest { Available = true });

    public Task<Courier> AssignOrderAsync(string courierId, string orderId)
    {
        return PostAsync<Courier>($"couriers/{courierId}/orders/assign", new OrderAssignment { OrderId = orderId });
    }

    public Task<Courier> ReleaseOrderAsync(string courierId, string orderId)
    {
        return PostAsync<Courier>($"couriers/{courierId}/orders/release", new OrderAssignment { OrderId = orderId });
    }
}
