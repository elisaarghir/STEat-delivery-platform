using System.Runtime.Serialization;

using System.Text.Json.Serialization;

namespace DeliveryService.Shared;

[DataContract]
public class Address
{
    [DataMember(Name = "streetNumber", IsRequired = true)] public string StreetNumber { get; set; } = "";
    [DataMember(Name = "streetName", IsRequired = true)] public string StreetName { get; set; } = "";
    [DataMember(Name = "postalCode", IsRequired = true)] public string PostalCode { get; set; } = "";
    [DataMember(Name = "city", IsRequired = true)] public string City { get; set; } = "";
    [DataMember(Name = "latitude")][JsonPropertyName("latitude")] public double? Latitude { get; set; }
    [DataMember(Name = "longitude")][JsonPropertyName("longitude")] public double? Longitude { get; set; }

    public Address Copy() => (Address)MemberwiseClone();

    public bool HasCoordinates() => Latitude is >= -90 and <= 90 && Longitude is >= -180 and <= 180;

    public bool IsComplete() =>
        (HasCoordinates() || !string.IsNullOrWhiteSpace(StreetNumber)
        && !string.IsNullOrWhiteSpace(StreetName)
        && !string.IsNullOrWhiteSpace(PostalCode))
        && !string.IsNullOrWhiteSpace(City);

    // "10 rue de la Paix, 75002 Paris"
    public override string ToString() => $"{StreetNumber} {StreetName}, {PostalCode} {City}";
}
