using CoreWCF;
using CoreWCF.Web;

namespace gateway;

[ServiceContract]
public interface IGatewayContract
{
    [OperationContract]
    [WebInvoke(Method = "*", UriTemplate = "*", BodyStyle = WebMessageBodyStyle.Bare)]
    Task<Stream> Forward(Stream body);
}