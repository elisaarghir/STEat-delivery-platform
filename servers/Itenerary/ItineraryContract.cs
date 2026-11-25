using CoreWCF;
using CoreWCF.Web;
using DeliveryService.Shared;
using System.Net;
using System.Runtime.Serialization;
using System.Text.Json.Serialization;

namespace ItineraryServer
{

    [DataContract]
    public class ItineraryRequest
    {
        [DataMember(Name = "origin")] public Address Origin { get; set; } = new();
        [DataMember(Name = "originPosition")] public Position? OriginPosition { get; set; }
        [DataMember(Name = "destination", IsRequired = true)] public Address Destination { get; set; } = new();
    }

    [DataContract]
    public class ItineraryResponse
    {
        [DataMember(Name = "start_position")] public Station? StartStation { get; set; }
        [DataMember(Name = "end_position")] public Station? EndStation { get; set; }
        [DataMember(Name = "legs")] public List<RouteLeg> Legs { get; set; } = [];

        // Plain properties (a get-only [DataMember] is rejected by the serializer): filled by FromLegs.
        [DataMember(Name = "totalDistanceMeters")] public double TotalDistanceMeters { get; set; }
        [DataMember(Name = "totalDistanceSeconds")] public double TotalDurationSeconds { get; set; }

        public static ItineraryResponse FromLegs(List<RouteLeg> legs, Station? startStation = null, Station? endStation = null) => new()
        {
            StartStation = startStation,
            EndStation = endStation,
            Legs = legs,
            TotalDistanceMeters = legs.Sum(l => l.DistanceMeter),
            TotalDurationSeconds = legs.Sum(l => l.DistanceSec)
        };
    }

    [ServiceContract]
    public interface IItineraryContract
    {
        [OperationContract]
        [WebInvoke(Method = "POST",
               UriTemplate = "/itinerary",
               RequestFormat = WebMessageFormat.Json,
               ResponseFormat = WebMessageFormat.Json,
               BodyStyle = WebMessageBodyStyle.Bare)]
        Task<ItineraryResponse> GetItinerary(ItineraryRequest request);

    }
}