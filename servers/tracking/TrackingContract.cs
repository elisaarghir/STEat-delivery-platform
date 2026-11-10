using CoreWCF;
using CoreWCF.Web;
using System.Runtime.Serialization;

namespace TrackingServer;

public static class TrackingStatus
{
    public const string InProgress = "IN_PROGRESS";
    public const string Completed = "COMPLETED";
}

[DataContract]
public class Position
{
    [DataMember(Name = "lat")] public double Lat { get; set; }
    [DataMember(Name = "lng")] public double Lng { get; set; }
}

[DataContract]
public class DeliveryTracking
{
    [DataMember(Name = "followId")] public string FollowId { get; set; } = "";
    [DataMember(Name = "orderId")] public string OrderId { get; set; } = "";
    [DataMember(Name = "status")] public string Status { get; set; } = "";
    [DataMember(Name = "position")] public Position? Position { get; set; }
    [DataMember(Name = "startedAt")] public string StartedAt { get; set; } = "";
    [DataMember(Name = "updatedAt")] public string UpdatedAt { get; set; } = "";
    [DataMember(Name = "completedAt")] public string? CompletedAt { get; set; }
}

[DataContract]
public class StartTrackingRequest
{
    [DataMember(Name = "orderId")] public string OrderId { get; set; } = "";
}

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
