using CoreWCF;
using CoreWCF.Web;
using System.Net;

namespace gateway;

[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall)]
public class GatewayService : IGatewayContract
{
    // En-têtes qu'on ne recopie pas tels quels (gérés par HttpClient / CoreWCF)
    private static readonly HashSet<string> SkippedRequestHeaders = new(StringComparer.OrdinalIgnoreCase)
        { "Host", "Connection", "Content-Length", "Transfer-Encoding", "Expect" };

    private static readonly HashSet<string> SkippedResponseHeaders = new(StringComparer.OrdinalIgnoreCase)
        { "Connection", "Content-Length", "Transfer-Encoding", "Content-Type", "Keep-Alive" };

    private readonly GatewaySettings _settings;
    private readonly HttpClient _http;
    private readonly ILogger<GatewayService> _logger;

    public GatewayService(GatewaySettings settings, HttpClient http, ILogger<GatewayService> logger)
    {
        _settings = settings;
        _http = http;
        _logger = logger;
    }

    public async Task<Stream> Forward(Stream body)
    {
        var web = WebOperationContext.Current;
        var incoming = web.IncomingRequest;
        var outgoing = web.OutgoingResponse;

        var requestUri = incoming.UriTemplateMatch.RequestUri;
        string pathAndQuery = requestUri.PathAndQuery;
        string path = requestUri.AbsolutePath;

        // Choix du serveur cible selon le début du chemin
        string target;
        string forwardedPath = pathAndQuery;

        if (path.StartsWith(_settings.CooPrefix, StringComparison.OrdinalIgnoreCase))
        {
            target = _settings.CooUrl;
            if (_settings.StripCooPrefix)
                forwardedPath = "/" + pathAndQuery[_settings.CooPrefix.Length..];
        }
        else if (path.StartsWith(_settings.Ps7Prefix, StringComparison.OrdinalIgnoreCase))
        {
            target = _settings.Ps7Url;
            if (_settings.StripPs7Prefix)
                forwardedPath = "/" + pathAndQuery[_settings.Ps7Prefix.Length..];
        }
        else
        {
            target = _settings.FrontUrl;
        }

        var targetUri = new Uri(new Uri(target), forwardedPath);
        var method = new HttpMethod(incoming.Method);
        var forwarded = new HttpRequestMessage(method, targetUri);

        // Corps (uniquement si la méthode peut en avoir un)
        if (method != HttpMethod.Get && method != HttpMethod.Head && body != null)
        {
            forwarded.Content = new StreamContent(body);
            if (!string.IsNullOrEmpty(incoming.ContentType))
                forwarded.Content.Headers.TryAddWithoutValidation("Content-Type", incoming.ContentType);
        }

        // En-têtes de la requête
        foreach (string name in incoming.Headers.AllKeys)
        {
            if (name is null || SkippedRequestHeaders.Contains(name) ||
                name.Equals("Content-Type", StringComparison.OrdinalIgnoreCase))
                continue;

            var value = incoming.Headers[name];
            if (!forwarded.Headers.TryAddWithoutValidation(name, value))
                forwarded.Content?.Headers.TryAddWithoutValidation(name, value);
        }

        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(forwarded, HttpCompletionOption.ResponseHeadersRead);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Gateway] {Method} {Uri} failed", method, targetUri);
            outgoing.StatusCode = HttpStatusCode.BadGateway;
            return Stream.Null;
        }

        // Réponse : statut, en-têtes, type de contenu, corps
        outgoing.StatusCode = response.StatusCode;

        foreach (var h in response.Headers.Concat(response.Content.Headers))
        {
            if (SkippedResponseHeaders.Contains(h.Key)) continue;
            outgoing.Headers[h.Key] = string.Join(", ", h.Value);
        }

        if (response.Content.Headers.ContentType is { } ct)
            outgoing.ContentType = ct.ToString();

        return await response.Content.ReadAsStreamAsync();
    }
}