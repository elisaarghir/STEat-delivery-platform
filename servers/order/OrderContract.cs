using CoreWCF;
using CoreWCF.Web;
using System.Runtime.Serialization;

namespace order;

public static class OrderStatus
{
    public const string Pending = "PENDING";
    public const string Accepted = "ACCEPTED";
    public const string Delivered = "DELIVERED";
}

[DataContract]
public class DeliveryOrder
{
    [DataMember(Name = "id")] public string Id { get; set; } = "";
    [DataMember(Name = "userAddress")] public string UserAddress { get; set; } = "";
    [DataMember(Name = "restaurantAddress")] public string RestaurantAddress { get; set; } = "";
    [DataMember(Name = "distance")] public double Distance { get; set; }
    [DataMember(Name = "price")] public double Price { get; set; }
    [DataMember(Name = "status")] public string Status { get; set; } = "";
    [DataMember(Name = "followId")] public string? FollowId { get; set; }
    [DataMember(Name = "createdAt")] public string CreatedAt { get; set; } = "";
}

[DataContract]
public class NewOrderRequest
{
    [DataMember(Name = "userAddress")] public string UserAddress { get; set; } = "";
    [DataMember(Name = "restaurantAddress")] public string RestaurantAddress { get; set; } = "";
    [DataMember(Name = "distance")] public double Distance { get; set; }
    [DataMember(Name = "price")] public double Price { get; set; }
}

[ServiceContract]
public interface IOrderContract
{
    [OperationContract]
    [WebInvoke(Method = "POST",
               UriTemplate = "orders",
               RequestFormat = WebMessageFormat.Json,
               ResponseFormat = WebMessageFormat.Json,
               BodyStyle = WebMessageBodyStyle.Bare)]
    DeliveryOrder CreateOrder(NewOrderRequest request);

    [OperationContract]
    [WebGet(UriTemplate = "orders/{id}",
            ResponseFormat = WebMessageFormat.Json)]
    DeliveryOrder GetOrder(string id);

    [OperationContract]
    [WebGet(UriTemplate = "orders",
            ResponseFormat = WebMessageFormat.Json)]
    List<DeliveryOrder> GetAllOrders();

    [OperationContract]
    [WebInvoke(Method = "POST",
               UriTemplate = "orders/{id}/accept",
               RequestFormat = WebMessageFormat.Json,
               ResponseFormat = WebMessageFormat.Json,
               BodyStyle = WebMessageBodyStyle.WrappedRequest)]
    DeliveryOrder AcceptOrder(string id, string followId);

    [OperationContract]
    [WebInvoke(Method = "POST",
               UriTemplate = "orders/{id}/deliver",
               ResponseFormat = WebMessageFormat.Json,
               BodyStyle = WebMessageBodyStyle.Bare)]
    DeliveryOrder DeliverOrder(string id);
}
