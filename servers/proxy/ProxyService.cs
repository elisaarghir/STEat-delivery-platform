using CoreWCF;
using CoreWCF.Channels;
using CoreWCF.Web;
using System.Text;
using System.Xml;

namespace proxy;

[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall)]
public class ProxyService : IProxyContract
{
    private readonly ILogger<ProxyService> _logger;

    public ProxyService(ILogger<ProxyService> logger)
    {
        _logger = logger;
    }

    public async Task<CatchReply> Catch(Stream body)
    {
        // Lire le JSON envoyé par le client
        using var reader = new StreamReader(body);
        string json = await reader.ReadToEndAsync();

        var ctx = WebOperationContext.Current;
        string method = ctx.IncomingRequest.Method;
        string path = ctx.IncomingRequest.UriTemplateMatch?.RequestUri.AbsolutePath ?? "/";

        _logger.LogInformation("Request caught! {Method} {Path}\n{Body}", method, path, json);

        return new CatchReply
        {
            Status = "caught",
            Message = "Your request was caught successfully by the proxy.",
            Method = method,
            Path = path
        };
    }
}