using CoreWCF;
using CoreWCF.Web;
using DeliveryService.Shared;
using System.Runtime.Serialization;

namespace DeliveryServer;

[DataContract]
public class DeliveryRequest
{
    [DataMember(Name = "items", IsRequired = true)] public List<QuoteItem> Items { get; set; } = [];
    [DataMember(Name = "restaurantAddress", IsRequired = true)] public Address RestaurantAddress { get; set; } = new();
    [DataMember(Name = "userAddress", IsRequired = true)] public Address UserAddress { get; set; } = new();
    [DataMember(Name = "preparationTimeMinutes", IsRequired = true)] public int PreparationTimeMinutes { get; set; }
    [DataMember(Name = "requestedDeliveryTime", IsRequired = false)] public string? RequestedDeliveryTime { get; set; }
}

[ServiceContract]
public interface IDeliveryService
{
    [OperationContract]
    [WebInvoke(Method = "POST",
               UriTemplate = "delivery/request",
               RequestFormat = WebMessageFormat.Json,
               ResponseFormat = WebMessageFormat.Json,
               BodyStyle = WebMessageBodyStyle.Bare)]
    Task<DeliveryQuote> AskForDelivery(DeliveryRequest request);

    [OperationContract]
    [WebInvoke(Method = "POST",
               UriTemplate = "quotes/{quoteId}/accept",
               ResponseFormat = WebMessageFormat.Json,
               BodyStyle = WebMessageBodyStyle.Bare)]
    Task<DeliveryOrder> AcceptQuote(string quoteId);

    [OperationContract]
    [WebGet(UriTemplate = "deliveries/{id}/get",
            ResponseFormat = WebMessageFormat.Json)]
    Task<DeliveryOrder> GetDelivery(string id);

    [OperationContract]
    [WebInvoke(Method = "POST",
               UriTemplate = "deliveries/{id}/demo?readyAt={readyAt}",
               ResponseFormat = WebMessageFormat.Json,
               BodyStyle = WebMessageBodyStyle.Bare)]
    Task<DeliveryOrder> RunDemoDelivery(string id, string readyAt);
}