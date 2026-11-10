using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace DeliveryService.Shared
{
    [DataContract]
    public class Position
    {

        [DataMember(Name = "lat")][JsonPropertyName("lat")] public double Latitude { get; set; }
        [DataMember(Name = "long")][JsonPropertyName("lng")] public double Longitude { get; set; }

        public Position() { }

        public Position(double latitude, double longitude)
        {
            Latitude = latitude;
            Longitude = longitude;
        }
    }

    [DataContract]
    public class Station
    {
        [DataMember(Name = "number")][JsonPropertyName("number")] public int Number { get; set; }
        [DataMember(Name = "name")][JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
        [DataMember(Name = "position")][JsonPropertyName("position")] public Position Position { get; set; } = new();
        [DataMember(Name = "status")][JsonPropertyName("status")] public string Status { get; set; } = string.Empty;
        [DataMember(Name = "available_bikes")][JsonPropertyName("available_bikes")] public int AvailableBikes { get; set; }
        [DataMember(Name = "available_bike_stands")][JsonPropertyName("available_bike_stands")] public int AvailableBikeStands { get; set; }
    }

    [DataContract]
    public class RouteLeg
    {
        [DataMember(Name = "type")] public string Type { get; set; } = string.Empty;
        [DataMember(Name = "distance_meter")] public double DistanceMeter { get; set; }
        [DataMember(Name = "distance_sec")] public double DistanceSec { get; set; }
        [DataMember(Name = "geometryGeoJson")] public string? GeometryGeoJson { get; set; }

    }
}
