using CoreWCF;
using CoreWCF.Web;
using System.Runtime.Serialization;
using System.Text.Json.Serialization;
namespace Itenerary
{
    [DataContract]
    public class Position
    {
        
        [DataMember(Name = "lat")]  [JsonPropertyName("lat")] public double Latitude  { get; set; }
        [DataMember(Name = "long")] [JsonPropertyName("lng")] public double Longitude { get; set; }

        public Position() { }

        public Position(double latitude, double longitude) {
            Latitude  = latitude;
            Longitude = longitude;
        }
    }

    [DataContract]
    public class Station
    {
        [DataMember(Name = "number")]               [JsonPropertyName("number")]               public int    Number              { get; set; }
        [DataMember(Name = "name")]                 [JsonPropertyName("name")]                 public string Name               { get; set; } = string.Empty;
        [DataMember(Name = "position")]             [JsonPropertyName("position")]             public Position Position          { get; set; } = new();
        [DataMember(Name = "status")]               [JsonPropertyName("status")]               public string Status             { get; set; } = string.Empty;
        [DataMember(Name = "available_bikes")]      [JsonPropertyName("available_bikes")]      public int    AvailableBikes     { get; set; }
        [DataMember(Name = "available_bike_stands")][JsonPropertyName("available_bike_stands")]public int    AvailableBikeStands{ get; set; }
    }

    [DataContract]
    public class RouteLeg
    {
        [DataMember(Name = "type")] public string Type { get; set; } = string.Empty;
        [DataMember(Name = "distance_meter")] public double DistanceMeter { get; set; }
        [DataMember(Name = "distance_sec")] public double DistanceSec { get; set; }
        [DataMember(Name = "geometryGeoJson")] public string? GeometryGeoJson { get; set; }

    }

    [DataContract]
    public class ItineraryResponse
    {
        [DataMember(Name = "start_position")] public Station? StartStation { get; set; }
        [DataMember(Name = "end_position")] public Station? EndStation { get; set; }
        [DataMember(Name = "legs")] public List<RouteLeg> Legs { get; set; } = [];
        [DataMember(Name = "totalDistanceMeters")] public double TotalDistanceMeters => Legs.Sum(l => l.DistanceMeter);
        [DataMember(Name = "totalDistanceSeconds")] public double TotalDurationSeconds => Legs.Sum(l => l.DistanceSec);
    }

    [ServiceContract]
    public interface IItineraryContract
    {
        [OperationContract]
        [WebInvoke(Method = "POST",
               UriTemplate = "/coords",
               RequestFormat = WebMessageFormat.Json,
               ResponseFormat = WebMessageFormat.Json,
               BodyStyle = WebMessageBodyStyle.Wrapped)]
        Task<ItineraryResponse> GetItineraryByCoords(double originLat, double originLong,  double destlat, double destlong, string city);

        [OperationContract]
        [WebInvoke(Method = "POST",
               UriTemplate = "/address",
               RequestFormat = WebMessageFormat.Json,
               ResponseFormat = WebMessageFormat.Json,
               BodyStyle = WebMessageBodyStyle.Wrapped)]
        Task<ItineraryResponse> GetItineraryByAddress(string originAdd, string destinationAdd, string city);

    }
}
