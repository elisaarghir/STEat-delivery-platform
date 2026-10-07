using CoreWCF;
using CoreWCF.Channels;
using CoreWCF.Web;
using System.Runtime.Serialization;
using System.Text;
using System.Xml;

namespace proxy;

[DataContract]
public class CatchReply
{
    [DataMember(Name = "status")] public string Status { get; set; } = "";
    [DataMember(Name = "message")] public string Message { get; set; } = "";
    [DataMember(Name = "method")] public string Method { get; set; } = "";
    [DataMember(Name = "path")] public string Path { get; set; } = "";
}

[ServiceContract]
public interface IProxyContract
{
    // Method="*" et UriTemplate="*" : attrape toutes les méthodes HTTP et tous les chemins
    [OperationContract]
    [WebInvoke(Method = "*",
               UriTemplate = "*",
               ResponseFormat = WebMessageFormat.Json,
               BodyStyle = WebMessageBodyStyle.Bare)]
    Task<CatchReply> Catch(Stream body);
}