using CoreWCF;
using CoreWCF.Web;
using System.Runtime.Serialization;

namespace PricingServer;

[DataContract]
public class PricingRequest
{
    [DataMember(Name = "legs", IsRequired = true)] public List<PricingLeg> Legs { get; set; } = [];
    [DataMember(Name = "itemCount", IsRequired = true)] public int ItemCount { get; set; }
    [DataMember(Name = "availableCouriers", IsRequired = true)] public int AvailableCouriers { get; set; }
}

[DataContract]
public class PricingLeg
{
    [DataMember(Name = "type", IsRequired = true)] public string Type { get; set; } = "";
    [DataMember(Name = "distance_meter", IsRequired = true)] public decimal DistanceMeters { get; set; }
}

[DataContract]
public class PricingReply
{
    [DataMember(Name = "price")] public decimal Price { get; set; }
    [DataMember(Name = "currency")] public string Currency { get; set; } = "EUR";
}

[ServiceContract]
public interface IPricingContract
{
    [OperationContract]
    [WebInvoke(Method = "POST", UriTemplate = "pricing/calculate", RequestFormat = WebMessageFormat.Json, ResponseFormat = WebMessageFormat.Json, BodyStyle = WebMessageBodyStyle.Bare)]
    PricingReply Calculate(PricingRequest request);
}
