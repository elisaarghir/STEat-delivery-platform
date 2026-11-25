using System.Runtime.Serialization;
using System.Text.Json.Serialization;

namespace DeliveryService.Shared;

// Messages exchanged with the cache server (port 8007).
// Every property carries the same name for CoreWCF ([DataMember]) and for HttpClient /
// System.Text.Json ([JsonPropertyName]), so a client can read the replies with ReadFromJsonAsync.

[DataContract]
public class GeoPoint
{
    [DataMember(Name = "lat")][JsonPropertyName("lat")] public double Lat { get; set; }
    [DataMember(Name = "lng")][JsonPropertyName("lng")] public double Lng { get; set; }

    public GeoPoint() { }

    public GeoPoint(double lat, double lng)
    {
        Lat = lat;
        Lng = lng;
    }
}

// Same JSON shape as a JCDecaux station, so it can also be read as a Station.
[DataContract]
public class CachedStation
{
    [DataMember(Name = "number")][JsonPropertyName("number")] public int Number { get; set; }
    [DataMember(Name = "name")][JsonPropertyName("name")] public string Name { get; set; } = "";
    [DataMember(Name = "position")][JsonPropertyName("position")] public GeoPoint Position { get; set; } = new();
    [DataMember(Name = "status")][JsonPropertyName("status")] public string Status { get; set; } = "";
    [DataMember(Name = "available_bikes")][JsonPropertyName("available_bikes")] public int AvailableBikes { get; set; }
    [DataMember(Name = "available_bike_stands")][JsonPropertyName("available_bike_stands")] public int AvailableBikeStands { get; set; }
}

[DataContract]
public class DirectionsRequest
{
    // "foot-walking" or "cycling-regular" (OpenRouteService profiles)
    [DataMember(Name = "profile", IsRequired = true)][JsonPropertyName("profile")] public string Profile { get; set; } = "";
    [DataMember(Name = "start", IsRequired = true)][JsonPropertyName("start")] public GeoPoint Start { get; set; } = new();
    [DataMember(Name = "end", IsRequired = true)][JsonPropertyName("end")] public GeoPoint End { get; set; } = new();
}

[DataContract]
public class DirectionsReply
{
    [DataMember(Name = "profile")][JsonPropertyName("profile")] public string Profile { get; set; } = "";
    [DataMember(Name = "distanceMeters")][JsonPropertyName("distanceMeters")] public double DistanceMeters { get; set; }
    [DataMember(Name = "durationSeconds")][JsonPropertyName("durationSeconds")] public double DurationSeconds { get; set; }
    [DataMember(Name = "geometryGeoJson")][JsonPropertyName("geometryGeoJson")] public string? GeometryGeoJson { get; set; }
}

[DataContract]
public class CacheStats
{
    [DataMember(Name = "entries")][JsonPropertyName("entries")] public int Entries { get; set; }
    [DataMember(Name = "hits")][JsonPropertyName("hits")] public long Hits { get; set; }
    [DataMember(Name = "misses")][JsonPropertyName("misses")] public long Misses { get; set; }
    [DataMember(Name = "hitRate")][JsonPropertyName("hitRate")] public double HitRate { get; set; }
    [DataMember(Name = "expiredRemoved")][JsonPropertyName("expiredRemoved")] public long ExpiredRemoved { get; set; }
    [DataMember(Name = "stationsEntries")][JsonPropertyName("stationsEntries")] public int StationsEntries { get; set; }
    [DataMember(Name = "geocodeEntries")][JsonPropertyName("geocodeEntries")] public int GeocodeEntries { get; set; }
    [DataMember(Name = "directionsEntries")][JsonPropertyName("directionsEntries")] public int DirectionsEntries { get; set; }
}
