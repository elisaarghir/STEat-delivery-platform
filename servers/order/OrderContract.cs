using CoreWCF;
using CoreWCF.Web;
using DeliveryService.Shared;

namespace OrderServer;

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
    [WebGet(UriTemplate = "orders?status={status}",
            ResponseFormat = WebMessageFormat.Json)]
    List<DeliveryOrder> GetOrders(string? status);

    [OperationContract]
    [WebGet(UriTemplate = "orders/{id}/details?courierId={courierId}&lat={lat}&long={long}",
            ResponseFormat = WebMessageFormat.Json)]
    Task<JobDetails> GetJobDetails(string id, string courierId, double lat, double @long);

    [OperationContract]
    [WebInvoke(Method = "POST",
               UriTemplate = "orders/{id}/accept",
               RequestFormat = WebMessageFormat.Json,
               ResponseFormat = WebMessageFormat.Json,
               BodyStyle = WebMessageBodyStyle.Bare)]
    Task<DeliveryOrder> AcceptOrder(string id, AcceptOrderRequest request);

    [OperationContract]
    [WebInvoke(Method = "POST",
               UriTemplate = "orders/{id}/deliver",
               ResponseFormat = WebMessageFormat.Json,
               BodyStyle = WebMessageBodyStyle.Bare)]
    Task<DeliveryOrder> DeliverOrder(string id);

    [OperationContract]
    [WebInvoke(Method = "POST",
               UriTemplate = "orders/{id}/fail",
               RequestFormat = WebMessageFormat.Json,
               ResponseFormat = WebMessageFormat.Json,
               BodyStyle = WebMessageBodyStyle.Bare)]
    Task<DeliveryOrder> FailOrder(string id, FailOrderRequest request);

    [OperationContract]
    [WebInvoke(Method = "POST",
               UriTemplate = "orders/{id}/demo?readyAt={readyAt}",
               ResponseFormat = WebMessageFormat.Json,
               BodyStyle = WebMessageBodyStyle.Bare)]
    Task<DeliveryOrder> RunDemoDelivery(string id, string readyAt);
}
