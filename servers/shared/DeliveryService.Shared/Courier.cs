using System.Runtime.Serialization;

namespace DeliveryService.Shared;

[DataContract]
public class Courier
{
    [DataMember(Name = "id")] public string Id { get; set; } = "";
    [DataMember(Name = "name")] public string Name { get; set; } = "";
    [DataMember(Name = "phone")] public string Phone { get; set; } = "";
    [DataMember(Name = "available")] public bool Available { get; set; }
    [DataMember(Name = "currentOrderIds")] public List<string> CurrentOrderIds { get; set; } = [];
    [DataMember(Name = "createdAt")] public string CreatedAt { get; set; } = "";
    [DataMember(Name = "updatedAt")] public string UpdatedAt { get; set; } = "";

    public Courier Copy()
    {
        var copy = (Courier)MemberwiseClone();
        copy.CurrentOrderIds = [.. CurrentOrderIds];
        return copy;
    }
}

[DataContract]
public class CourierDetails
{
    [DataMember(Name = "name")] public string Name { get; set; } = "";
    [DataMember(Name = "phone")] public string Phone { get; set; } = "";
}

[DataContract]
public class AvailabilityRequest
{
    [DataMember(Name = "available")] public bool? Available { get; set; }
}

[DataContract]
public class OrderAssignment
{
    [DataMember(Name = "orderId")] public string OrderId { get; set; } = "";
}
