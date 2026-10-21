using CoreWCF;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace proxy;

[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall)]
public class ProxyService : IProxyContract
{
    private readonly HttpClient _http;
    private readonly string _target;
    private readonly string _jcDecauxApiKey;
    private readonly string _jcDecauxBaseUrl;
    private readonly ILogger<ProxyService> _logger;

    
    private static readonly Dictionary<string, string> CityToContract = new(StringComparer.OrdinalIgnoreCase)
    {
        { "Lyon","lyon"},
        { "Nantes","nantes"},
        { "Marseille","marseille"},
        { "Amiens","amiens"},
        { "Mulhouse","mulhouse"},
        { "Nancy","nancy"},
        { "Creteil","creteil"},
        { "Cergy-Pontoise","cergy-pontoise"},
        { "Toulouse","toulouse"},
        { "Rouen","rouen"},
    };

    public ProxyService(IHttpClientFactory factory, IConfiguration config, ILogger<ProxyService> logger)
    {
        _http            = factory.CreateClient();
        _logger          = logger;
        _target          = config["URL:target"] ?? throw new InvalidOperationException("URL:target is missing in appsettings.json");
        _jcDecauxApiKey  = config["JCDecaux:ApiKey"] ?? throw new InvalidOperationException("JCDecaux:ApiKey is missing in appsettings.json");
        _jcDecauxBaseUrl = config["JCDecaux:BaseUrl"] ?? "https://api.jcdecaux.com/vls/v1";
    }

    public async Task<List<Station>> GetStations(string city)
    {
        if (!CityToContract.TryGetValue(city, out string? contract))
        {
            _logger.LogWarning("City '{City}' not found in JCDecaux contract mapping.", city);
            return [];
        }

        string url = $"{_jcDecauxBaseUrl}/stations?contract={Uri.EscapeDataString(contract)}&apiKey={_jcDecauxApiKey}";
        _logger.LogInformation("Fetching stations for contract '{Contract}' from JCDecaux.", contract);

        try
        {
            var jcStations = await _http.GetFromJsonAsync<List<JcStation>>(url);
            if (jcStations == null) return [];

            return jcStations.Select(s => new Station
            {
                Number = s.Number,
                Name = s.Name,
                Status  = s.Status,
                AvailableBikes = s.AvailableBikes,
                AvailableBikeStands = s.AvailableBikeStands,
                Position = new StationPosition
                {
                    Lat = s.Position?.Lat ?? 0,
                    Lng = s.Position?.Lng ?? 0
                }
            }).ToList();
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Failed to reach JCDecaux API.");
            return [];
        }
    }

    public async Task<DeliveryReply> Redirect(DeliveryRequest request)
    {
        _logger.LogInformation("Request caught: {User} / {Restaurant} / {Price} -> {Target}",
            request.UserAddress, request.RestaurantAddress, request.CurrentPrice, _target + "/askForDelivery");

        try
        {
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


internal class JcStation
{
    [JsonPropertyName("number")]                public int         Number              { get; set; }
    [JsonPropertyName("name")]                  public string      Name                { get; set; } = "";
    [JsonPropertyName("status")]                public string      Status              { get; set; } = "";
    [JsonPropertyName("available_bikes")]       public int         AvailableBikes      { get; set; }
    [JsonPropertyName("available_bike_stands")] public int         AvailableBikeStands { get; set; }
    [JsonPropertyName("position")]              public JcPosition? Position            { get; set; }
}

internal class JcPosition
{
    [JsonPropertyName("lat")] public double Lat { get; set; }
    [JsonPropertyName("lng")] public double Lng { get; set; }
}