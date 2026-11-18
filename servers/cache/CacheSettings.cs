namespace CacheServer;

// Values read once from appsettings.json (section "Cache", "OpenRouteService", "JcDecaux").
public class CacheSettings
{
    public required string OrsApiKey { get; init; }
    public required string OrsBaseUrl { get; init; }
    public required string JcDecauxApiKey { get; init; }
    public required string JcDecauxBaseUrl { get; init; }

    public required TimeSpan StationsTtl { get; init; }
    public required TimeSpan GeocodeTtl { get; init; }
    public required TimeSpan DirectionsTtl { get; init; }
    public required int CoordinateDecimals { get; init; }
    public required TimeSpan CleanupInterval { get; init; }

    public static CacheSettings FromConfiguration(IConfiguration config)
    {
        var settings = new CacheSettings
        {
            OrsApiKey = config["OpenRouteService:ApiKey"] ?? "",
            OrsBaseUrl = (config["OpenRouteService:BaseUrl"] ?? "https://api.openrouteservice.org").TrimEnd('/'),
            JcDecauxApiKey = config["JcDecaux:ApiKey"]
                ?? throw new InvalidOperationException("JcDecaux:ApiKey is missing in appsettings.json"),
            JcDecauxBaseUrl = (config["JcDecaux:BaseUrl"] ?? "https://api.jcdecaux.com/vls/v1").TrimEnd('/'),

            StationsTtl = TimeSpan.FromSeconds(config.GetValue("Cache:StationsTtlSeconds", 60)),
            GeocodeTtl = TimeSpan.FromHours(config.GetValue("Cache:GeocodeTtlHours", 24)),
            DirectionsTtl = TimeSpan.FromMinutes(config.GetValue("Cache:DirectionsTtlMinutes", 30)),
            CoordinateDecimals = config.GetValue("Cache:CoordinateDecimals", 4),
            CleanupInterval = TimeSpan.FromSeconds(config.GetValue("Cache:CleanupIntervalSeconds", 60))
        };

        if (settings.CleanupInterval <= TimeSpan.Zero)
        {
            throw new InvalidOperationException("Cache:CleanupIntervalSeconds must be positive.");
        }

        if (settings.CoordinateDecimals is < 0 or > 6)
        {
            throw new InvalidOperationException("Cache:CoordinateDecimals must be between 0 and 6.");
        }

        return settings;
    }
}
