using CoreWCF;
using CoreWCF.Web;
using DeliveryService.Shared;

namespace CourierServer;

[ServiceContract]
public interface ICourierContract
{
    [OperationContract]
    [WebInvoke(Method = "POST",
               UriTemplate = "couriers",
               RequestFormat = WebMessageFormat.Json,
               ResponseFormat = WebMessageFormat.Json,
               BodyStyle = WebMessageBodyStyle.Bare)]
    Courier CreateCourier(CourierDetails details);

    [OperationContract]
    [WebGet(UriTemplate = "couriers/{id}",
            ResponseFormat = WebMessageFormat.Json)]
    Courier GetCourier(string id);

    [OperationContract]
    [WebGet(UriTemplate = "couriers?available={available}",
            ResponseFormat = WebMessageFormat.Json)]
    List<Courier> GetCouriers(string? available);

    [OperationContract]
    [WebInvoke(Method = "PUT",
               UriTemplate = "couriers/{id}",
               RequestFormat = WebMessageFormat.Json,
               ResponseFormat = WebMessageFormat.Json,
               BodyStyle = WebMessageBodyStyle.Bare)]
    Courier UpdateCourier(string id, CourierDetails details);

    [OperationContract]
    [WebInvoke(Method = "DELETE",
               UriTemplate = "couriers/{id}")]
    void DeleteCourier(string id);

    [OperationContract]
    [WebInvoke(Method = "POST",
               UriTemplate = "couriers/{id}/availability",
               RequestFormat = WebMessageFormat.Json,
               ResponseFormat = WebMessageFormat.Json,
               BodyStyle = WebMessageBodyStyle.Bare)]
    Courier SetAvailability(string id, AvailabilityRequest request);

    [OperationContract]
    [WebInvoke(Method = "POST",
               UriTemplate = "couriers/{id}/orders/assign",
               RequestFormat = WebMessageFormat.Json,
               ResponseFormat = WebMessageFormat.Json,
               BodyStyle = WebMessageBodyStyle.Bare)]
    Courier AssignOrder(string id, OrderAssignment assignment);

    [OperationContract]
    [WebInvoke(Method = "POST",
               UriTemplate = "couriers/{id}/orders/release",
               RequestFormat = WebMessageFormat.Json,
               ResponseFormat = WebMessageFormat.Json,
               BodyStyle = WebMessageBodyStyle.Bare)]
    Courier ReleaseOrder(string id, OrderAssignment assignment);
}
