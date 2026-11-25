using CoreWCF;
using CoreWCF.Web;
using DeliveryService.Shared;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace CacheServer;

[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall)]
public class CacheService : ICacheContract
{
    private static readonly HashSet<string> AllowedProfiles = ["foot-walking", "cycling-regular"];

    private readonly HttpClient _http;
    private readonly ILogger<CacheService> _logger;
    private readonly CacheSettings _settings;

    public CacheService(IHttpClientFactory factory, CacheSettings settings, ILogger<CacheService> logger)
    {
        _http = factory.CreateClient();
        _settings = settings;
        _logger = logger;
    }

    // ---------------------------------------------------------------- stations (JCDecaux)

    public async Task<List<CachedStation>> GetStations(string contract)
    {
        if (string.IsNullOrWhiteSpace(contract))
        {
            throw Fail(HttpStatusCode.BadRequest, "contract is required (e.g. ?contract=lyon).");
        }

        string normalized = contract.Trim().ToLowerInvariant();
        string key = $"stations:{normalized}";

        var (stations, hit) = await GetOrFetch(key, _settings.StationsTtl, () => FetchStationsAsync(normalized));
        _logger.LogInformation("[Cache] {Result} {Key} ({Count} stations)", hit ? "HIT" : "MISS", key, stations.Count);
        return stations;
    }

    private async Task<List<CachedStation>> FetchStationsAsync(string contract)
    {
        var stopwatch = Stopwatch.StartNew();
        string url = $"{_settings.JcDecauxBaseUrl}/stations?contract={Uri.EscapeDataString(contract)}&apiKey={Uri.EscapeDataString(_settings.JcDecauxApiKey)}";

        using var response = await _http.GetAsync(url);

        // JCDecaux answers 400 (or 404) when the contract does not exist: that is the caller's mistake, not an API failure.
        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.NotFound)
        {
            string details = await response.Content.ReadAsStringAsync();
            _logger.LogWarning("[JCDecaux] Unknown contract '{Contract}': {Details}", contract, details);
            throw Fail(HttpStatusCode.NotFound, $"Unknown JCDecaux contract '{contract}' (e.g. lyon, nantes, toulouse).");
        }

        await EnsureSuccessAsync(response, $"JCDecaux stations (contract '{contract}')");

        // The JCDecaux JSON matches the Station class of the shared project.
        var stations = await response.Content.ReadFromJsonAsync<List<Station>>();
        if (stations is null || stations.Count == 0)
        {
            throw Fail(HttpStatusCode.NotFound, $"JCDecaux returned no stations for contract '{contract}'.");
        }

        _logger.LogInformation("[JCDecaux] {Count} stations for '{Contract}' in {Elapsed} ms", stations.Count, contract, stopwatch.ElapsedMilliseconds);

        return stations.Select(s => new CachedStation
        {
            Number = s.Number,
            Name = s.Name,
            Position = new GeoPoint(s.Position.Latitude, s.Position.Longitude),
            Status = s.Status,
            AvailableBikes = s.AvailableBikes,
            AvailableBikeStands = s.AvailableBikeStands
        }).ToList();
    }

    // ---------------------------------------------------------------- geocoding (ORS)

    public async Task<GeoPoint> Geocode(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw Fail(HttpStatusCode.BadRequest, "text is required (e.g. ?text=10 rue de la Paix, 69002 Lyon).");
        }

        string key = $"geocode:{text.Trim().ToLowerInvariant()}";

        var (point, hit) = await GetOrFetch(key, _settings.GeocodeTtl, () => FetchGeocodeAsync(text.Trim()));
        _logger.LogInformation("[Cache] {Result} {Key} -> [{Lat}, {Lng}]", hit ? "HIT" : "MISS", key, point.Lat, point.Lng);
        return point;
    }

    private async Task<GeoPoint> FetchGeocodeAsync(string text)
    {
        var stopwatch = Stopwatch.StartNew();
        string url = $"{_settings.OrsGeocodeUrl}?text={Uri.EscapeDataString(text)}&size=1";

        using var httpRequest = new HttpRequestMessage(HttpMethod.Get, url);
        httpRequest.Headers.TryAddWithoutValidation("Authorization", _settings.OrsApiKey);
        using var response = await _http.SendAsync(httpRequest);
        await EnsureSuccessAsync(response, "OpenRouteService geocoding");

        var json = await response.Content.ReadFromJsonAsync<JsonObject>();
        var coords = json?["features"]?.AsArray().FirstOrDefault()?["geometry"]?["coordinates"]?.AsArray();

        if (coords is null || coords.Count < 2)
        {
            throw Fail(HttpStatusCode.NotFound, $"Address could not be found: '{text}'.");
        }

        // GeoJSON order is [longitude, latitude]
        var point = new GeoPoint(coords[1]!.GetValue<double>(), coords[0]!.GetValue<double>());
        _logger.LogInformation("[ORS] Geocoded '{Text}' in {Elapsed} ms", text, stopwatch.ElapsedMilliseconds);
        return point;
    }

    // ---------------------------------------------------------------- directions (ORS)

    public async Task<DirectionsReply> GetDirections(DirectionsRequest request)
    {
        if (request is null || request.Start is null || request.End is null)
        {
            throw Fail(HttpStatusCode.BadRequest, "profile, start and end are required.");
        }

        string profile = (request.Profile ?? "").Trim().ToLowerInvariant();
        if (!AllowedProfiles.Contains(profile))
        {
            throw Fail(HttpStatusCode.BadRequest, $"profile must be one of: {string.Join(", ", AllowedProfiles)}.");
        }

        if (!IsValid(request.Start) || !IsValid(request.End))
        {
            throw Fail(HttpStatusCode.BadRequest, "start and end must be valid coordinates (lat in [-90, 90], lng in [-180, 180]).");
        }

        // Rounded coordinates in the key: two points a few meters apart share the same route.
        string key = $"directions:{profile}:{Round(request.Start)}->{Round(request.End)}";

        var (reply, hit) = await GetOrFetch(key, _settings.DirectionsTtl, () => FetchDirectionsAsync(profile, request.Start, request.End));
        _logger.LogInformation("[Cache] {Result} {Key} ({Distance:F0} m, {Duration:F0} s)", hit ? "HIT" : "MISS", key, reply.DistanceMeters, reply.DurationSeconds);
        return reply;
    }

    private async Task<DirectionsReply> FetchDirectionsAsync(string profile, GeoPoint start, GeoPoint end)
    {
        var stopwatch = Stopwatch.StartNew();
        var body = new
        {
            coordinates = new[]
            {
                new[] { start.Lng, start.Lat },
                new[] { end.Lng, end.Lat }
            }
        };

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, $"{_settings.OrsDirectionsUrl}/{profile}/geojson");
        httpRequest.Headers.TryAddWithoutValidation("Authorization", _settings.OrsApiKey);
        httpRequest.Content = JsonContent.Create(body);

        using var response = await _http.SendAsync(httpRequest);
        await EnsureSuccessAsync(response, $"OpenRouteService directions ({profile})");

        var json = await response.Content.ReadFromJsonAsync<JsonObject>();
        var feature = json?["features"]?.AsArray().FirstOrDefault();
        var summary = feature?["properties"]?["summary"];

        if (summary is null)
        {
            throw Fail(HttpStatusCode.BadGateway, $"OpenRouteService returned no route for profile '{profile}'.");
        }

        _logger.LogInformation("[ORS] Directions {Profile} in {Elapsed} ms", profile, stopwatch.ElapsedMilliseconds);

        return new DirectionsReply
        {
            Profile = profile,
            // ORS omits "distance"/"duration" when start == end
            DistanceMeters = summary["distance"]?.GetValue<double>() ?? 0,
            DurationSeconds = summary["duration"]?.GetValue<double>() ?? 0,
            GeometryGeoJson = feature?["geometry"]?.ToJsonString()
        };
    }

    // ---------------------------------------------------------------- stats

    public CacheStats GetStats()
    {
        long hits = CacheStore.Hits;
        long misses = CacheStore.Misses;

        return new CacheStats
        {
            Entries = CacheStore.Count,
            Hits = hits,
            Misses = misses,
            HitRate = hits + misses == 0 ? 0 : Math.Round((double)hits / (hits + misses), 3),
            ExpiredRemoved = CacheStore.ExpiredRemoved,
            StationsEntries = CacheStore.CountByPrefix("stations:"),
            GeocodeEntries = CacheStore.CountByPrefix("geocode:"),
            DirectionsEntries = CacheStore.CountByPrefix("directions:")
        };
    }

    public CacheStats Clear()
    {
        int removed = CacheStore.Clear();
        CacheStore.ResetCounters();
        _logger.LogInformation("[Cache] Cleared {Count} entries", removed);
        return GetStats();
    }

    // ---------------------------------------------------------------- helpers

    private async Task<(T Value, bool Hit)> GetOrFetch<T>(string key, TimeSpan ttl, Func<Task<T>> fetch) where T : class
    {
        // TTL <= 0 in appsettings.json = cache disabled for this kind of request.
        if (ttl <= TimeSpan.Zero)
        {
            return (await fetch(), false);
        }

        try
        {
            return await CacheStore.GetOrFetchAsync(key, ttl, fetch);
        }
        catch (WebFaultException<string>)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Network error, timeout, unexpected JSON...: the caller gets a 502, nothing is cached.
            _logger.LogError(ex, "[Cache] Fetch failed for {Key}", key);
            throw Fail(HttpStatusCode.BadGateway, $"External API call failed for '{key}': {ex.Message}");
        }
    }

    private string Round(GeoPoint p)
    {
        string format = "F" + _settings.CoordinateDecimals;
        return $"{p.Lat.ToString(format, CultureInfo.InvariantCulture)},{p.Lng.ToString(format, CultureInfo.InvariantCulture)}";
    }

    private static bool IsValid(GeoPoint p) =>
        p.Lat is >= -90 and <= 90 && p.Lng is >= -180 and <= 180 && !(p.Lat == 0 && p.Lng == 0);

    private async Task EnsureSuccessAsync(HttpResponseMessage response, string operation)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        string body = await response.Content.ReadAsStringAsync();
        _logger.LogError("[{Operation}] HTTP {Status}: {Body}", operation, (int)response.StatusCode, body);

        // The external API failed (bad key, quota exceeded, server down...): 502 Bad Gateway.
        throw Fail(HttpStatusCode.BadGateway, $"{operation} failed with HTTP {(int)response.StatusCode}.");
    }

    private WebFaultException<string> Fail(HttpStatusCode code, string message)
    {
        _logger.LogWarning("{Code} {Message}", (int)code, message);
        return new WebFaultException<string>(message, code);
    }
}
