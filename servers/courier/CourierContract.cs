using CoreWCF;
using CoreWCF.Web;
using DeliveryService.Shared;

namespace CourierServer;

[ServiceContract]
public interface ICourierContract
{
    [OperationContract]
    [WebInvoke(Method = "POST",
               UriTemplate = "createCourier",
               RequestFormat = WebMessageFormat.Json,
               ResponseFormat = WebMessageFormat.Json,
               BodyStyle = WebMessageBodyStyle.Bare)]
    Courier CreateCourier(CourierDetails details);

    [OperationContract]
    [WebGet(UriTemplate = "getCourier/{id}",
            ResponseFormat = WebMessageFormat.Json)]
    Courier GetCourier(string id);

    [OperationContract]
    [WebGet(UriTemplate = "getCouriers?available={available}",
            ResponseFormat = WebMessageFormat.Json)]
    List<Courier> GetCouriers(string? available);

    [OperationContract]
    [WebInvoke(Method = "PUT",
               UriTemplate = "updateCourier/{id}",
               RequestFormat = WebMessageFormat.Json,
               ResponseFormat = WebMessageFormat.Json,
               BodyStyle = WebMessageBodyStyle.Bare)]
    Courier UpdateCourier(string id, CourierDetails details);

    [OperationContract]
    [WebInvoke(Method = "DELETE",
               UriTemplate = "deleteCourier/{id}")]
    void DeleteCourier(string id);

    [OperationContract]
    [WebInvoke(Method = "POST",
               UriTemplate = "setAvailability/{id}",
               RequestFormat = WebMessageFormat.Json,
               ResponseFormat = WebMessageFormat.Json,
               BodyStyle = WebMessageBodyStyle.Bare)]
    Courier SetAvailability(string id, AvailabilityRequest request);
}
