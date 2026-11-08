using CoreWCF;
using DeliveryService.Shared;
using Microsoft.Extensions.Configuration;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.Json;

namespace QuoteServer;

public static class QuoteConfig
{
    // Fixed for now: there are always 5 available couriers.
    public const int AvailableCouriers = 5;
}

[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall, IncludeExceptionDetailInFaults = true)] // TODO: remove IncludeExceptionDetailInFaults once debugged
public class QuoteService : IQuoteContract
{
    private static readonly HttpClient Http = new();

    private sealed record Leg(string Type, double DistanceMeter, double DurationSec);

    private readonly Uri _itineraryUrl;
    private readonly Uri _pricingUrl;

    public QuoteService(IConfiguration configuration)
    {
        try
        {
            _itineraryUrl = GetUrl(configuration, "Services:ItineraryUrl");
            _pricingUrl = GetUrl(configuration, "Services:PricingUrl");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Quote] Configuration error: {ex.Message}");
            throw;
        }
    }

    public async Task<DeliveryQuote> CreateQuote(QuoteRequest request)
    {
        Validate(request);

        // The courier is assumed to be at the restaurant once the preparation is done,
        // so the route only covers restaurant -> user.
        var legs = await GetLegsAsync(request.RestaurantAddress, request.UserAddress);
        var distanceMeters = legs.Sum(l => l.DistanceMeter);
        var durationSeconds = legs.Sum(l => l.DurationSec);

        var pricing = await PostAsync<PricingRequest, PricingReply>(_pricingUrl, new PricingRequest
        {
            Legs = legs.Select(l => new PricingLeg { Type = l.Type, DistanceMeters = (decimal)l.DistanceMeter }).ToList(),
            ItemCount = request.Items.Sum(i => i.Quantity),
            AvailableCouriers = QuoteConfig.AvailableCouriers
        });

        // Delivery time = preparation + route duration.
        var estimatedMinutes = (int)Math.Ceiling(request.PreparationTimeMinutes + durationSeconds / 60.0);

        var quote = new DeliveryQuote
        {
            Id = Guid.NewGuid().ToString("N"),
            Price = pricing.Price,
            Currency = pricing.Currency,
            EstimatedDeliveryMinutes = estimatedMinutes,
            DistanceMeters = distanceMeters,
            CreatedAt = DateTime.UtcNow.ToString("o")
        };

        return quote;
    }

    private static Uri GetUrl(IConfiguration configuration, string key) =>
        new(configuration[key] ?? throw new InvalidOperationException($"{key} is missing in appsettings.json"));

    private static void Validate(QuoteRequest request)
    {
        if (request.Items.Count == 0 || request.Items.Any(i => i.Quantity <= 0))
            throw new FaultException("At least one item with a positive quantity is required.");
        if (!request.RestaurantAddress.IsComplete() || !request.UserAddress.IsComplete())
            throw new FaultException("Restaurant and user addresses need a street number, a street name, a postal code and a city.");
        if (request.PreparationTimeMinutes < 0)
            throw new FaultException("Preparation time cannot be negative.");
    }

    private async Task<List<Leg>> GetLegsAsync(Address origin, Address destination)
    {
        // The itinerary contract uses BodyStyle.Wrapped: parameters in, "<Method>Result" out.
        var payload = JsonSerializer.Serialize(new { origin, destination }, new JsonSerializerOptions(JsonSerializerDefaults.Web));

        using var content = new StringContent(payload, Encoding.UTF8, "application/json");
        using var response = await Http.PostAsync(_itineraryUrl + "/itinerary", content);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"{_itineraryUrl} returned {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement
            .GetProperty("legs")
            .EnumerateArray()
            .Select(l => new Leg(
                l.GetProperty("type").GetString() ?? "",
                l.GetProperty("distance_meter").GetDouble(),
                l.GetProperty("distance_sec").GetDouble()))
            .ToList();
    }

    private static async Task<TResponse> PostAsync<TRequest, TResponse>(Uri url, TRequest body)
    {
        using var buffer = new MemoryStream();
        new DataContractJsonSerializer(typeof(TRequest)).WriteObject(buffer, body);

        using var content = new ByteArrayContent(buffer.ToArray());
        content.Headers.ContentType = new("application/json");

        using var response = await Http.PostAsync(url, content);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"{url} returned {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");

        await using var reply = await response.Content.ReadAsStreamAsync();
        return (TResponse)new DataContractJsonSerializer(typeof(TResponse)).ReadObject(reply)!;
    }
}