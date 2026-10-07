using CoreWCF;
using CoreWCF.Web;
using System.Runtime.Serialization;

namespace DeliveryServer;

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

[ServiceContract]
public interface IDeliveryService
{
    [OperationContract]
    [WebInvoke(Method = "POST",
               UriTemplate = "askForDelivery",
               RequestFormat = WebMessageFormat.Json,
               ResponseFormat = WebMessageFormat.Json,
               BodyStyle = WebMessageBodyStyle.Bare)]
    DeliveryReply AskForDelivery(DeliveryRequest request);
}