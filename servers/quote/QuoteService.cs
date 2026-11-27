using CoreWCF;
using CoreWCF.Web;
using DeliveryService.Shared;
using Microsoft.Extensions.Configuration;
using System.Net;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.Json;

namespace QuoteServer;

public static class QuoteConfig
{
    public const int FallbackAvailableCouriers = 1;
}

[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall, IncludeExceptionDetailInFaults = true)] // TODO: remove IncludeExceptionDetailInFaults once debugged
public class QuoteService : IQuoteContract
{
    private static readonly HttpClient Http = new();

    private sealed record Leg(string Type, double DistanceMeter, double DurationSec);

    private readonly Uri _itineraryUrl;
    private readonly Uri _pricingUrl;
    private readonly Uri _courierUrl;
    private readonly TimeSpan _validity;

    public QuoteService(IConfiguration configuration)
    {
        try
        {
            _itineraryUrl = GetUrl(configuration, "Services:ItineraryUrl");
            _pricingUrl = GetUrl(configuration, "Services:PricingUrl");
            _courierUrl = GetUrl(configuration, "Services:CourierUrl");
            _validity = TimeSpan.FromMinutes(configuration.GetValue("Quote:ValidityMinutes", 10.0));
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
        var availableCouriers = await GetAvailableCouriersAsync();

        var pricing = await PostAsync<PricingRequest, PricingReply>(_pricingUrl, new PricingRequest
        {
            Legs = legs.Select(l => new PricingLeg { Type = l.Type, DistanceMeters = (decimal)l.DistanceMeter }).ToList(),
            ItemCount = request.Items.Sum(i => i.Quantity),
            AvailableCouriers = availableCouriers
        });

        // Delivery time = preparation + route duration.
        var estimatedMinutes = (int)Math.Ceiling(request.PreparationTimeMinutes + durationSeconds / 60.0);

        var now = DateTime.UtcNow;
        var validUntil = now + _validity;

        string? requestedDeliveryTime = null;
        if (TryParseRequestedTime(request.RequestedDeliveryTime, out var requested))
        {
            var earliest = now.AddMinutes(estimatedMinutes);
            if (requested < earliest.AddMinutes(-1))
                throw new WebFaultException<string>(
                    $"The delivery cannot arrive before {earliest:o} ({estimatedMinutes} min from now).", HttpStatusCode.Conflict);
            requestedDeliveryTime = requested.ToString("o");
        }

        var quote = new DeliveryQuote
        {
            Id = Guid.NewGuid().ToString("N"),
            Price = pricing.Price,
            Currency = pricing.Currency,
            EstimatedDeliveryMinutes = estimatedMinutes,
            DistanceMeters = distanceMeters,
            RestaurantAddress = request.RestaurantAddress,
            UserAddress = request.UserAddress,
            CreatedAt = now.ToString("o"),
            ValidUntil = validUntil.ToString("o"),
            RequestedDeliveryTime = requestedDeliveryTime
        };

        QuoteStore.RemoveExpiredBefore(now - _validity);
        QuoteStore.Save(quote, validUntil);
        return quote;
    }

    public DeliveryQuote GetQuote(string id)
    {
        var entry = QuoteStore.Get(id)
            ?? throw new WebFaultException<string>($"Quote '{id}' not found.", HttpStatusCode.NotFound);

        if (entry.ValidUntil < DateTime.UtcNow)
            throw new WebFaultException<string>($"Quote '{id}' expired at {entry.Quote.ValidUntil}.", HttpStatusCode.Gone);

        return entry.Quote;
    }

    public DeliveryQuote AcceptQuote(string id)
    {
        return QuoteStore.Accept(id, out var quote) switch
        {
            AcceptResult.NotFound => throw new WebFaultException<string>($"Quote '{id}' not found.", HttpStatusCode.NotFound),
            AcceptResult.Expired => throw new WebFaultException<string>($"Quote '{id}' has expired, ask for a new quote.", HttpStatusCode.Gone),
            AcceptResult.AlreadyAccepted => throw new WebFaultException<string>($"Quote '{id}' was already accepted.", HttpStatusCode.Conflict),
            _ => quote!
        };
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
        if (!string.IsNullOrWhiteSpace(request.RequestedDeliveryTime) && !TryParseRequestedTime(request.RequestedDeliveryTime, out _))
            throw new WebFaultException<string>(
                $"requestedDeliveryTime '{request.RequestedDeliveryTime}' is not a date with a time zone, e.g. 2026-11-27T13:30:00+01:00.", HttpStatusCode.BadRequest);
    }

    private static bool TryParseRequestedTime(string? value, out DateTime utc)
    {
        utc = default;
        if (string.IsNullOrWhiteSpace(value)
            || !DateTimeOffset.TryParse(value, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out var parsed))
            return false;
        utc = parsed.UtcDateTime;
        return true;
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

    private async Task<int> GetAvailableCouriersAsync()
    {
        try
        {
            await using var reply = await Http.GetStreamAsync(new Uri(_courierUrl, "couriers?available=true"));
            var couriers = (List<Courier>)new DataContractJsonSerializer(typeof(List<Courier>)).ReadObject(reply)!;
            return couriers.Count;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Quote] Courier service unavailable, using {QuoteConfig.FallbackAvailableCouriers} available courier(s): {ex.Message}");
            return QuoteConfig.FallbackAvailableCouriers;
        }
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