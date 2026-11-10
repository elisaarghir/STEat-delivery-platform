using CoreWCF;
using CoreWCF.Web;
using DeliveryService.Shared;

namespace TrackingServer;

[ServiceContract]
public interface ITrackingContract
{
    [OperationContract]
    [WebInvoke(Method = "POST",
               UriTemplate = "startTracking",
               RequestFormat = WebMessageFormat.Json,
               ResponseFormat = WebMessageFormat.Json,
               BodyStyle = WebMessageBodyStyle.Bare)]
    DeliveryTracking StartTracking(StartTrackingRequest request);

    [OperationContract]
    [WebGet(UriTemplate = "getTracking/{followId}",
            ResponseFormat = WebMessageFormat.Json)]
    DeliveryTracking GetTracking(string followId);

    [OperationContract]
    [WebInvoke(Method = "POST",
               UriTemplate = "updatePosition/{followId}",
               RequestFormat = WebMessageFormat.Json,
               ResponseFormat = WebMessageFormat.Json,
               BodyStyle = WebMessageBodyStyle.Bare)]
    DeliveryTracking UpdatePosition(string followId, Position position);

    [OperationContract]
    [WebInvoke(Method = "POST",
               UriTemplate = "completeTracking/{followId}",
               ResponseFormat = WebMessageFormat.Json,
               BodyStyle = WebMessageBodyStyle.Bare)]
    DeliveryTracking CompleteTracking(string followId);
}
