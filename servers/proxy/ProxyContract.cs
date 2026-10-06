using System.Text;
using System.Xml;
using CoreWCF;
using CoreWCF.Channels;

namespace proxy;

[ServiceContract]
public interface IProxyContract
{
    // "*" = catch every SOAP action, whatever the client sends
    [OperationContract(Action = "*", ReplyAction = "*")]
    Task<Message> Catch(Message request);
}