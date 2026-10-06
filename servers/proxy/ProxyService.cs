using System.Text;
using System.Xml;
using CoreWCF;
using CoreWCF.Channels;

namespace proxy;

[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall)]
public class ProxyService : IProxyContract
{
    private readonly ILogger<ProxyService> _logger;

    public ProxyService(ILogger<ProxyService> logger)
    {
        _logger = logger;
    }

    public Task<Message> Catch(Message request)
    {
        string action = request.Headers.Action ?? "(none)";

        // Read the incoming SOAP envelope so we can display it
        var sb = new StringBuilder();
        using (var writer = XmlWriter.Create(sb, new XmlWriterSettings { OmitXmlDeclaration = true }))
        {
            request.WriteMessage(writer);
        }

        _logger.LogInformation("Request caught! Action: {Action}\n{Body}", action, sb.ToString());

        // Reply to the client with a SOAP message
        Message reply = Message.CreateMessage(
            request.Version,
            "http://tempuri.org/ProxyReply",
            "Your request was caught successfully by the proxy.");

        return Task.FromResult(reply);
    }
}