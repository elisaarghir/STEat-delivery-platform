using CoreWCF;
using CoreWCF.Web;
using System.Runtime.Serialization;

namespace CourierServer;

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

[ServiceContract]
public interface ICourierContract
{
    [OperationContract]
    [WebInvoke(Method = "POST",
               UriTemplate = "createCourier",
               RequestFormat = WebMessageFormat.Json,
               ResponseFormat = WebMessageFormat.Json,
               BodyStyle = WebMessageBodyStyle.Bare)]
    Courier CreateCourier(CourierDetails details);

    [OperationContract]
    [WebGet(UriTemplate = "getCourier/{id}",
            ResponseFormat = WebMessageFormat.Json)]
    Courier GetCourier(string id);

    [OperationContract]
    [WebGet(UriTemplate = "getCouriers?available={available}",
            ResponseFormat = WebMessageFormat.Json)]
    List<Courier> GetCouriers(string? available);

    [OperationContract]
    [WebInvoke(Method = "PUT",
               UriTemplate = "updateCourier/{id}",
               RequestFormat = WebMessageFormat.Json,
               ResponseFormat = WebMessageFormat.Json,
               BodyStyle = WebMessageBodyStyle.Bare)]
    Courier UpdateCourier(string id, CourierDetails details);

    [OperationContract]
    [WebInvoke(Method = "DELETE",
               UriTemplate = "deleteCourier/{id}")]
    void DeleteCourier(string id);

    [OperationContract]
    [WebInvoke(Method = "POST",
               UriTemplate = "setAvailability/{id}",
               RequestFormat = WebMessageFormat.Json,
               ResponseFormat = WebMessageFormat.Json,
               BodyStyle = WebMessageBodyStyle.Bare)]
    Courier SetAvailability(string id, AvailabilityRequest request);
}
