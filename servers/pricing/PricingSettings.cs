namespace PricingServer;

public class PricingSettings
{
    public decimal BaseFee { get; set; }
    public decimal WalkPricePerKilometer { get; set; }
    public decimal BikePricePerKilometer { get; set; }
    public decimal PricePerAdditionalItem { get; set; }
    public decimal MinimumPrice { get; set; }
    public decimal SingleCourierMultiplier { get; set; }
}
