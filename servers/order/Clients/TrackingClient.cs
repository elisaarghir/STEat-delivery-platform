using DeliveryService.Shared;

namespace OrderServer;

public class TrackingClient : JsonServiceClient
{
    public TrackingClient(HttpClient http) : base(http, "Tracking")
    {
    }

    public Task<DeliveryTracking> StartTrackingAsync(string orderId)
    {
        return PostAsync<DeliveryTracking>("tracking", new StartTrackingRequest { OrderId = orderId });
    }

    public Task<DeliveryTracking> UpdatePositionAsync(string followId, Position position) =>
        PostAsync<DeliveryTracking>($"tracking/{followId}/position/update", position);

    public Task<DeliveryTracking> CompleteTrackingAsync(string followId)
    {
        return PostAsync<DeliveryTracking>($"tracking/{followId}/complete");
    }
}
