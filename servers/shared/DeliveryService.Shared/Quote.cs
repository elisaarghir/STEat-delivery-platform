using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using System.Threading.Tasks;

namespace DeliveryService.Shared
{
    [DataContract]
    public class QuoteItem
    {
        [DataMember(Name = "name", IsRequired = true)] public string Name { get; set; } = "";
        [DataMember(Name = "quantity", IsRequired = true)] public int Quantity { get; set; }
    }

    [DataContract]
    public class QuoteRequest
    {
        [DataMember(Name = "items", IsRequired = true)] public List<QuoteItem> Items { get; set; } = [];
        [DataMember(Name = "restaurantAddress", IsRequired = true)] public Address RestaurantAddress { get; set; } = new();
        [DataMember(Name = "userAddress", IsRequired = true)] public Address UserAddress { get; set; } = new();
        [DataMember(Name = "preparationTimeMinutes", IsRequired = true)] public int PreparationTimeMinutes { get; set; }
        [DataMember(Name = "requestedDeliveryTime", IsRequired = false)] public string? RequestedDeliveryTime { get; set; }
    }

    [DataContract]
    public class DeliveryQuote
    {
        [DataMember(Name = "id")] public string Id { get; set; } = "";
        [DataMember(Name = "price")] public decimal Price { get; set; }
        [DataMember(Name = "currency")] public string Currency { get; set; } = "EUR";
        [DataMember(Name = "estimatedDeliveryMinutes")] public int EstimatedDeliveryMinutes { get; set; }
        [DataMember(Name = "distanceMeters")] public double DistanceMeters { get; set; }
        [DataMember(Name = "restaurantAddress")] public Address RestaurantAddress { get; set; } = new();
        [DataMember(Name = "userAddress")] public Address UserAddress { get; set; } = new();
        [DataMember(Name = "createdAt")] public string CreatedAt { get; set; } = "";
        [DataMember(Name = "validUntil")] public string ValidUntil { get; set; } = "";
        [DataMember(Name = "requestedDeliveryTime")] public string? RequestedDeliveryTime { get; set; }
    }
}
