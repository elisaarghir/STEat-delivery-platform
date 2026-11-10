using System.Runtime.Serialization;

namespace DeliveryService.Shared;

[DataContract]
public class Address
{
    [DataMember(Name = "streetNumber", IsRequired = true)] public string StreetNumber { get; set; } = "";
    [DataMember(Name = "streetName", IsRequired = true)] public string StreetName { get; set; } = "";
    [DataMember(Name = "postalCode", IsRequired = true)] public string PostalCode { get; set; } = "";
    [DataMember(Name = "city", IsRequired = true)] public string City { get; set; } = "";

    public bool IsComplete() =>
        !string.IsNullOrWhiteSpace(StreetNumber)
        && !string.IsNullOrWhiteSpace(StreetName)
        && !string.IsNullOrWhiteSpace(PostalCode)
        && !string.IsNullOrWhiteSpace(City);

    // "10 rue de la Paix, 75002 Paris"
    public override string ToString() => $"{StreetNumber} {StreetName}, {PostalCode} {City}";
}