using System.Runtime.Serialization;

namespace DeliveryService.Shared;

public static class TrackingStatus
{
    public const string InProgress = "IN_PROGRESS";
    public const string Completed = "COMPLETED";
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

    public DeliveryTracking Copy()
    {
        var copy = (DeliveryTracking)MemberwiseClone();
        copy.Position = Position == null ? null : new Position(Position.Latitude, Position.Longitude);
        return copy;
    }
}

[DataContract]
public class StartTrackingRequest
{
    [DataMember(Name = "orderId")] public string OrderId { get; set; } = "";
}
