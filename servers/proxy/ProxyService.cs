using CoreWCF;
using CoreWCF.Channels;
using CoreWCF.Web;
using System.Text;
using System.Xml;

namespace proxy;

[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall)]
public class ProxyService : IProxyContract
{
    private readonly HttpClient _http;
    private readonly string _target;
    private readonly ILogger<ProxyService> _logger;

    public ProxyService(IHttpClientFactory factory, IConfiguration config, ILogger<ProxyService> logger)
    {
        _http = factory.CreateClient();
        _logger = logger;
        _target = config["URL:target"]
            ?? throw new InvalidOperationException("Proxy:TargetUrl is missing");
    }

    public async Task<DeliveryReply> Redirect(DeliveryRequest request)
    {
        _logger.LogInformation("Request caught: {User} / {Restaurant} / {Price} -> {Target}",
            request.UserAddress, request.RestaurantAddress, request.CurrentPrice, _target + "/askForDelivery");

        try
        {
            // POST the same data, as JSON, to the Core server
            using var response = await _http.PostAsJsonAsync(_target + "/askForDelivery", request);
            response.EnsureSuccessStatusCode();

            var reply = await response.Content.ReadFromJsonAsync<DeliveryReply>();
            return reply ?? new DeliveryReply { Status = "error", Message = "Empty reply from delivery server." };
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Delivery server unreachable or returned an error");
            return new DeliveryReply { Status = "error", Message = "Delivery server unreachable." };
        }
    }
}