using CoreWCF;
using CoreWCF.Web;
using System.Runtime.Serialization;

namespace proxy;

[DataContract]
public class DeliveryRequest
{
    [DataMember(Name = "userAddress")] public string UserAddress { get; set; } = "";
    [DataMember(Name = "restaurantAddress")] public string RestaurantAddress { get; set; } = "";
    [DataMember(Name = "currentPrice")] public double CurrentPrice { get; set; }
}

[DataContract]
public class DeliveryReply
{
    [DataMember(Name = "status")] public string Status { get; set; } = "";
    [DataMember(Name = "message")] public string Message { get; set; } = "";
}

[DataContract]
public class StationPosition
{
    [DataMember(Name = "lat")] public double Lat { get; set; }
    [DataMember(Name = "lng")] public double Lng { get; set; }
}

[DataContract]
public class Station
{
    [DataMember(Name = "number")]               public int    Number               { get; set; }
    [DataMember(Name = "name")]                 public string Name                 { get; set; } = "";
    [DataMember(Name = "position")]             public StationPosition Position    { get; set; } = new();
    [DataMember(Name = "status")]               public string Status               { get; set; } = "";
    [DataMember(Name = "available_bikes")]      public int    AvailableBikes       { get; set; }
    [DataMember(Name = "available_bike_stands")]public int    AvailableBikeStands  { get; set; }
}


[ServiceContract]
public interface IProxyContract
{
    [OperationContract]
    [WebInvoke(Method = "POST",
               UriTemplate = "redirect",
               RequestFormat = WebMessageFormat.Json,
               ResponseFormat = WebMessageFormat.Json,
               BodyStyle = WebMessageBodyStyle.Bare)]
    Task<DeliveryReply> Redirect(DeliveryRequest request);

    [OperationContract]
    [WebGet(UriTemplate = "stations?city={city}",
            ResponseFormat = WebMessageFormat.Json)]
    Task<List<Station>> GetStations(string city);
}