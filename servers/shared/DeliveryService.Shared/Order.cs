using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace DeliveryService.Shared
{
    public static class OrderStatus
    {
        public const string Pending = "PENDING";
        public const string Accepted = "ACCEPTED";
        public const string Delivered = "DELIVERED";
        public const string Failed = "FAILED";
    }

    public static class FailureReason
    {
        public const string ClientNotFound = "CLIENT_NOT_FOUND";
        public const string DeliveryPointUnreachable = "DELIVERY_POINT_UNREACHABLE";
        public const string NoCourier = "NO_COURIER";

        public static readonly IReadOnlyList<string> All = [ClientNotFound, DeliveryPointUnreachable];
    }

    [DataContract]
    public class FailOrderRequest
    {
        [DataMember(Name = "reason")] public string Reason { get; set; } = "";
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
        [DataMember(Name = "courierId")] public string? CourierId { get; set; }
        [DataMember(Name = "followId")] public string? FollowId { get; set; }
        [DataMember(Name = "createdAt")] public string CreatedAt { get; set; } = "";
        [DataMember(Name = "deliveredAt")] public string? DeliveredAt { get; set; }
        [DataMember(Name = "restaurantLocation")] public Address? RestaurantLocation { get; set; }
        [DataMember(Name = "userLocation")] public Address? UserLocation { get; set; }
        [DataMember(Name = "deliverBy")] public string? DeliverBy { get; set; }
        [DataMember(Name = "failureReason")] public string? FailureReason { get; set; }
        [DataMember(Name = "failedAt")] public string? FailedAt { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public bool? TopicCleanupPending { get; set; }

        public DeliveryOrder Copy()
        {
            var copy = (DeliveryOrder)MemberwiseClone();
            copy.RestaurantLocation = RestaurantLocation?.Copy();
            copy.UserLocation = UserLocation?.Copy();
            return copy;
        }
    }

    [DataContract]
    public class NewOrderRequest
    {
        [DataMember(Name = "userAddress")] public string UserAddress { get; set; } = "";
        [DataMember(Name = "restaurantAddress")] public string RestaurantAddress { get; set; } = "";
        [DataMember(Name = "distance")] public double Distance { get; set; }
        [DataMember(Name = "price")] public double Price { get; set; }
        [DataMember(Name = "restaurantLocation")] public Address? RestaurantLocation { get; set; }
        [DataMember(Name = "userLocation")] public Address? UserLocation { get; set; }
        [DataMember(Name = "estimatedDeliveryMinutes")] public int EstimatedDeliveryMinutes { get; set; }
        [DataMember(Name = "requestedDeliveryTime")] public string? RequestedDeliveryTime { get; set; }
    }

    //the file seen by the delivery person when he requests details about the job
    //to see if he can take more deliveries

    [DataContract]
    public class JobDetails
    {
        [DataMember(Name = "order")] public DeliveryOrder Order { get; set; } = new();
        [DataMember(Name = "routeToRestaurant")] public List<RouteLeg> RouteToRestaurant { get; set; } = [];
        [DataMember(Name = "routeToClient")] public List<RouteLeg> RouteToClient { get; set; } = [];
        [DataMember(Name = "minutesToRestaurant")] public int MinutesToRestaurant { get; set; }
        [DataMember(Name = "pickupAt")] public string? PickupAt { get; set; }
        [DataMember(Name = "otherJobsAtRestaurant")] public List<string> OtherJobsAtRestaurant { get; set; } = [];
        [DataMember(Name = "canAccept")] public bool CanAccept { get; set; }
        [DataMember(Name = "reason")] public string Reason { get; set; } = "";
    }

    [DataContract]
    public class AcceptOrderRequest
    {
        [DataMember(Name = "courierId")] public string CourierId { get; set; } = "";
        [DataMember(Name = "lat")] public double Lat { get; set; }
        [DataMember(Name = "long")] public double Long { get; set; }
    }

    public static class OrderEventType
    {
        public const string NewJob = "NEW_JOB";
        public const string JobTaken = "JOB_TAKEN";
        public const string JobAccepted = "JOB_ACCEPTED";
        public const string Delivered = "DELIVERED";
        public const string Failed = "FAILED";
        public const string JobExpired = "JOB_EXPIRED";
    }

    [DataContract]
    public class OrderEvent
    {
        [DataMember(Name = "type")] public string Type { get; set; } = "";
        [DataMember(Name = "order")] public DeliveryOrder Order { get; set; } = new();
    }
}
