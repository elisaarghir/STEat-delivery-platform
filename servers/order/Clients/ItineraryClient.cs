using DeliveryService.Shared;
using System.Runtime.Serialization;

namespace OrderServer;

[DataContract]
public class RouteRequest
{
    [DataMember(Name = "origin", EmitDefaultValue = false)] public Address? Origin { get; set; }
    [DataMember(Name = "originPosition", EmitDefaultValue = false)] public Position? OriginPosition { get; set; }
    [DataMember(Name = "destination")] public Address Destination { get; set; } = new();
}

[DataContract]
public class Route
{
    [DataMember(Name = "legs")] public List<RouteLeg> Legs { get; set; } = [];
    [DataMember(Name = "totalDistanceSeconds")] public double TotalSeconds { get; set; }
}

public class ItineraryClient : JsonServiceClient
{
    public ItineraryClient(HttpClient http) : base(http, "Itinerary")
    {
    }

    public Task<Route> GetRouteAsync(Position from, Address to)
    {
        return PostAsync<Route>("itinerary", new RouteRequest { OriginPosition = from, Destination = to });
    }

    public Task<Route> GetRouteAsync(Address from, Address to)
    {
        return PostAsync<Route>("itinerary", new RouteRequest { Origin = from, Destination = to });
    }
}
