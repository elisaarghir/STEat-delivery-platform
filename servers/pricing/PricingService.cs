using CoreWCF;

namespace PricingServer;

[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall)]
public class PricingService : IPricingContract
{
    private readonly PricingSettings _settings;

    public PricingService(PricingSettings settings)
    {
        _settings = settings;
    }

    public PricingReply Calculate(PricingRequest request)
    {
        decimal routePrice = 0m;
        foreach (var leg in request.Legs)
        {
            decimal rate = leg.Type switch
            {
                "WALK" => _settings.WalkPricePerKilometer,
                "BIKE" => _settings.BikePricePerKilometer,
                _ => throw new ArgumentException("Unknown transport type")
            };
            routePrice += rate * leg.DistanceMeters / 1000m;
        }

        decimal basePrice = _settings.BaseFee + routePrice + _settings.PricePerAdditionalItem * (request.ItemCount - 1);
        decimal multiplier = request.AvailableCouriers == 1 ? _settings.SingleCourierMultiplier : 1m;
        decimal price = Math.Max(_settings.MinimumPrice, basePrice) * multiplier;

        return new PricingReply { Price = decimal.Round(price, 2, MidpointRounding.AwayFromZero) };
    }
}
