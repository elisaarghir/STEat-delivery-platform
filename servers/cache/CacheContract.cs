using CoreWCF;
using CoreWCF.Web;
using DeliveryService.Shared;

namespace CacheServer;

[ServiceContract]
public interface ICacheContract
{
    // JCDecaux stations of a contract (e.g. "lyon"). Short TTL: available bikes change quickly.
    [OperationContract]
    [WebGet(UriTemplate = "stations?contract={contract}",
            ResponseFormat = WebMessageFormat.Json)]
    Task<List<CachedStation>> GetStations(string contract);

    // Address text -> coordinates (OpenRouteService geocoding). Long TTL: an address does not move.
    [OperationContract]
    [WebGet(UriTemplate = "geocode?text={text}",
            ResponseFormat = WebMessageFormat.Json)]
    Task<GeoPoint> Geocode(string text);

    // One route leg between two points (OpenRouteService directions).
    [OperationContract]
    [WebInvoke(Method = "POST",
               UriTemplate = "directions",
               RequestFormat = WebMessageFormat.Json,
               ResponseFormat = WebMessageFormat.Json,
               BodyStyle = WebMessageBodyStyle.Bare)]
    Task<DirectionsReply> GetDirections(DirectionsRequest request);

    // Hits / misses / entries: useful to show the cache working during the demo.
    [OperationContract]
    [WebGet(UriTemplate = "stats",
            ResponseFormat = WebMessageFormat.Json)]
    CacheStats GetStats();

    // Empties the cache (returns the stats after clearing).
    [OperationContract]
    [WebInvoke(Method = "DELETE",
               UriTemplate = "cache",
               ResponseFormat = WebMessageFormat.Json,
               BodyStyle = WebMessageBodyStyle.Bare)]
    CacheStats Clear();
}
