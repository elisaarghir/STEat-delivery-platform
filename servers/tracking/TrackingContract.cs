using CoreWCF;
using CoreWCF.Web;
using DeliveryService.Shared;

namespace TrackingServer;

[ServiceContract]
public interface ITrackingContract
{
    [OperationContract]
    [WebInvoke(Method = "POST",
               UriTemplate = "tracking",
               RequestFormat = WebMessageFormat.Json,
               ResponseFormat = WebMessageFormat.Json,
               BodyStyle = WebMessageBodyStyle.Bare)]
    DeliveryTracking StartTracking(StartTrackingRequest request);

    [OperationContract]
    [WebGet(UriTemplate = "tracking/{followId}",
            ResponseFormat = WebMessageFormat.Json)]
    DeliveryTracking GetTracking(string followId);

    [OperationContract]
    [WebInvoke(Method = "POST",
               UriTemplate = "tracking/{followId}/position/update",
               RequestFormat = WebMessageFormat.Json,
               ResponseFormat = WebMessageFormat.Json,
               BodyStyle = WebMessageBodyStyle.Bare)]
    DeliveryTracking UpdatePosition(string followId, Position position);

    [OperationContract]
    [WebInvoke(Method = "POST",
               UriTemplate = "tracking/{followId}/complete",
               ResponseFormat = WebMessageFormat.Json,
               BodyStyle = WebMessageBodyStyle.Bare)]
    DeliveryTracking CompleteTracking(string followId);
}
