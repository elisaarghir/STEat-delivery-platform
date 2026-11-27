using DeliveryService.Shared;
using System.Diagnostics;
using System.Text.Json;

namespace OrderServer;

internal sealed class DemoCourier(CourierClient couriers, TrackingClient tracking)
{
    private const string Name = "STEat demo courier";
    private const string Phone = "0000000000";
    private static readonly SemaphoreSlim RegistrationLock = new(1);

    public async Task<string> GetCourierIdAsync()
    {
        await RegistrationLock.WaitAsync();
        try
        {
            var courier = (await couriers.GetCouriersAsync())
                .FirstOrDefault(c => c.Name == Name && c.Phone == Phone)
                ?? await couriers.CreateCourierAsync(new CourierDetails { Name = Name, Phone = Phone });
            if (!courier.Available)
            {
                await couriers.MakeAvailableAsync(courier.Id);
            }
            return courier.Id;
        }
        finally
        {
            RegistrationLock.Release();
        }
    }

    public static List<Position> GetPositions(Route route)
    {
        var positions = new List<Position>();
        foreach (var leg in route.Legs.Where(leg => leg.GeometryGeoJson != null))
        {
            using var geometry = JsonDocument.Parse(leg.GeometryGeoJson!);
            foreach (var point in geometry.RootElement.GetProperty("coordinates").EnumerateArray())
            {
                positions.Add(new Position(point[1].GetDouble(), point[0].GetDouble()));
            }
        }
        return positions;
    }

    public async Task FollowRouteAsync(string followId, List<Position> positions, int seconds)
    {
        await tracking.UpdatePositionAsync(followId, positions[0]);
        var clock = Stopwatch.StartNew();
        for (int elapsed = 1; elapsed <= seconds; elapsed++)
        {
            TimeSpan wait = TimeSpan.FromSeconds(elapsed) - clock.Elapsed;
            if (wait > TimeSpan.Zero)
            {
                await Task.Delay(wait);
            }
            int index = elapsed * (positions.Count - 1) / seconds;
            await tracking.UpdatePositionAsync(followId, positions[index]);
        }
    }
}
