using CoreWCF;
using DeliveryService.Shared;
using Microsoft.Extensions.Caching.Memory;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace ItineraryServer
{
    [ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall, IncludeExceptionDetailInFaults = true)] // TODO: remove IncludeExceptionDetailInFaults once debugged
    public class ItineraryService : IItineraryContract
    {
        private readonly string _orsDirectionsUrl;
        private readonly string _orsGeocodeUrl;

        // One lock per JCDecaux contract (static: the service instance is created for every call).
        private static readonly ConcurrentDictionary<string, SemaphoreSlim> StationLocks = new();

        private readonly HttpClient _httpClient;
        private readonly ILogger<ItineraryService> _logger;
        private readonly IConfiguration _config;
        private readonly IMemoryCache _cache;

        private readonly string _orsApiKey;
        private readonly string _jcDecauxApiKey;
        private readonly string _jcDecauxBaseUrl;
        private readonly TimeSpan _stationsTtl;
        private readonly TimeSpan _geocodeTtl;

        public ItineraryService(HttpClient httpClient, ILogger<ItineraryService> logger, IConfiguration config, IMemoryCache cache)
        {
            _httpClient = httpClient;
            _logger = logger;
            _config = config;
            _cache = cache;

            try
            {
                _orsApiKey = config["OpenRouteService:ApiKey"] ?? string.Empty;
                _orsDirectionsUrl = (config["OpenRouteService:BaseUrl"] ?? "https://api.heigit.org/openrouteservice").TrimEnd('/');
                _orsGeocodeUrl = (config["OpenRouteService:GeocodeUrl"] ?? "https://api.heigit.org/pelias/v1").TrimEnd('/');
                _jcDecauxApiKey = config["JcDecaux:ApiKey"]
                    ?? throw new InvalidOperationException("JcDecaux:ApiKey is missing in appsettings.json");
                _jcDecauxBaseUrl = (config["JcDecaux:BaseUrl"] ?? "https://api.jcdecaux.com/vls/v1").TrimEnd('/');
                _stationsTtl = TimeSpan.FromSeconds(config.GetValue("Cache:StationsTtlSeconds", 60));
                _geocodeTtl = TimeSpan.FromHours(config.GetValue("Cache:GeocodeTtlHours", 24));
            }
            catch (Exception ex)
            {
                _logger.LogCritical(ex, "[Itinerary] Configuration error: {Message}", ex.Message);
                throw;
            }

            if (string.IsNullOrWhiteSpace(_orsApiKey))
                _logger.LogWarning("[Itinerary] OpenRouteService:ApiKey is empty in appsettings.json: geocoding and directions calls will most likely be rejected.");
        }

        public async Task<ItineraryResponse> GetItinerary(ItineraryRequest request)
        {
            var stopwatch = Stopwatch.StartNew();
            try
            {
                Validate(request);

                // Both addresses are guaranteed to be in the same city.
                var city = request.Destination.City.Trim();
                _logger.LogInformation("[Itinerary] Request received: '{Origin}' -> '{Destination}' (city: '{City}')",
                    request.Origin, request.Destination, city);

                if (request.OriginPosition == null && !string.Equals(city, request.Origin.City.Trim(), StringComparison.OrdinalIgnoreCase))
                    _logger.LogWarning("[Itinerary] Origin city '{OriginCity}' differs from destination city '{DestinationCity}': stations of '{DestinationCity}' will be used.",
                        request.Origin.City, request.Destination.City, request.Destination.City);

                // Step 1: addresses -> coordinates
                var originTask = request.OriginPosition != null ? Task.FromResult(request.OriginPosition) : GeocodeAsync(request.Origin);
                var destinationTask = GeocodeAsync(request.Destination);
                await Task.WhenAll(originTask, destinationTask);

                Position origin = await originTask;
                Position destination = await destinationTask;

                // Step 2: stations + legs
                var response = await ComputeItineraryAsync(origin, destination, city);

                _logger.LogInformation("[Itinerary] Done in {Elapsed} ms: {LegCount} leg(s), {Distance:F0} m, {Duration:F0} s",
                    stopwatch.ElapsedMilliseconds, response.Legs.Count, response.TotalDistanceMeters, response.TotalDurationSeconds);
                return response;
            }
            catch (FaultException ex)
            {
                _logger.LogWarning("[Itinerary] Invalid request: {Message}", ex.Message);
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[Itinerary] Failed after {Elapsed} ms for '{Origin}' -> '{Destination}': {Message}",
                    stopwatch.ElapsedMilliseconds, request.Origin, request.Destination, ex.Message);
                throw;
            }
        }

        private static void Validate(ItineraryRequest request)
        {
            if ((request.OriginPosition == null && IsMissing(request.Origin)) || IsMissing(request.Destination))
                throw new FaultException("Origin and destination need a street number, a street name, a postal code and a city.");
        }

        private static bool IsMissing(Address? address) => address is null || !address.IsComplete();

        private async Task<ItineraryResponse> ComputeItineraryAsync(Position origin, Position destination, string city)
        {
            List<Station> stations = await GetStationsAsync(city);

            var withBikes = stations.Where(s => s.Status == "OPEN" && s.AvailableBikes > 0).ToList();
            var withStands = stations.Where(s => s.Status == "OPEN" && s.AvailableBikeStands > 0).ToList();
            _logger.LogInformation("[Itinerary] {Total} stations in '{City}': {WithBikes} open with bikes, {WithStands} open with free stands",
                stations.Count, city, withBikes.Count, withStands.Count);

            Station? startStation = withBikes
                .OrderBy(s => CalculateDistanceKm(origin, s.Position))
                .FirstOrDefault();

            Station? endStation = withStands
                .OrderBy(s => CalculateDistanceKm(destination, s.Position))
                .FirstOrDefault();

            if (startStation == null || endStation == null || startStation.Number == endStation.Number)
            {
                _logger.LogWarning("[Itinerary] No usable station pair (start: {Start}, end: {End}). Falling back to a direct walk.",
                    startStation?.Name ?? "none", endStation?.Name ?? "none");
                var directWalkLeg = await CallOrsDirectionsAsync(origin, destination, "foot-walking");
                return ItineraryResponse.FromLegs([directWalkLeg]);
            }

            _logger.LogInformation("[Itinerary] Start station: #{Number} '{Name}' ({Distance:F2} km from origin, {Bikes} bikes)",
                startStation.Number, startStation.Name, CalculateDistanceKm(origin, startStation.Position), startStation.AvailableBikes);
            _logger.LogInformation("[Itinerary] End station: #{Number} '{Name}' ({Distance:F2} km from destination, {Stands} free stands)",
                endStation.Number, endStation.Name, CalculateDistanceKm(destination, endStation.Position), endStation.AvailableBikeStands);

            var leg1 = await CallOrsDirectionsAsync(origin, startStation.Position, "foot-walking");
            var leg2 = await CallOrsDirectionsAsync(startStation.Position, endStation.Position, "cycling-regular");
            var leg3 = await CallOrsDirectionsAsync(endStation.Position, destination, "foot-walking");

            double totalBikeDuration = leg1.DistanceSec + leg2.DistanceSec + leg3.DistanceSec;

            var directWalk = await CallOrsDirectionsAsync(origin, destination, "foot-walking");
            if (directWalk.DistanceSec < totalBikeDuration)
            {
                _logger.LogInformation("[Itinerary] Direct walking is faster ({WalkSec:F0}s vs {BikeSec:F0}s): returning the direct walk.",
                    directWalk.DistanceSec, totalBikeDuration);
                return ItineraryResponse.FromLegs([directWalk]);
            }

            _logger.LogInformation("[Itinerary] Walk + bike + walk is faster ({BikeSec:F0}s vs {WalkSec:F0}s on foot).",
                totalBikeDuration, directWalk.DistanceSec);
            return ItineraryResponse.FromLegs([leg1, leg2, leg3], startStation, endStation);
        }

        // ---------------------------------------------------------------- geocoding

        private async Task<Position> GeocodeAsync(Address address)
        {
            string text = address.ToString();
            string cacheKey = $"geocode:{text.ToLowerInvariant()}";

            if (_geocodeTtl > TimeSpan.Zero && _cache.TryGetValue(cacheKey, out Position? cached) && cached is not null)
            {
                _logger.LogInformation("[Cache] HIT geocode '{Address}'", text);
                return cached;
            }

            _logger.LogInformation("[ORS] Geocoding '{Address}'", text);
            var stopwatch = Stopwatch.StartNew();

            string url = $"{_orsGeocodeUrl}/search?api_key={Uri.EscapeDataString(_orsApiKey)}&text={Uri.EscapeDataString(text)}&size=1";
            using var response = await _httpClient.GetAsync(url);
            await EnsureSuccessAsync(response, "OpenRouteService geocoding");

            var json = await response.Content.ReadFromJsonAsync<JsonObject>();
            var feature = json?["features"]?.AsArray().FirstOrDefault();
            var coords = feature?["geometry"]?["coordinates"]?.AsArray();

            if (coords == null || coords.Count < 2)
            {
                _logger.LogWarning("[ORS] Geocoding returned no result for '{Address}'.", text);
                throw new ArgumentException($"Address could not be found: '{text}'");
            }

            double lng = coords[0]!.GetValue<double>();
            double lat = coords[1]!.GetValue<double>();
            var position = new Position(lat, lng);

            _logger.LogInformation("[ORS] '{Address}' -> [{Lat}, {Lng}] in {Elapsed} ms", text, lat, lng, stopwatch.ElapsedMilliseconds);

            if (_geocodeTtl > TimeSpan.Zero)
                _cache.Set(cacheKey, position, _geocodeTtl);

            return position;
        }

        // ---------------------------------------------------------------- stations (cached)

        private async Task<List<Station>> GetStationsAsync(string city)
        {
            string contract = ResolveContract(city);
            string cacheKey = $"stations:{contract.ToLowerInvariant()}";

            if (_stationsTtl <= TimeSpan.Zero)
            {
                _logger.LogInformation("[Cache] Stations cache disabled (Cache:StationsTtlSeconds <= 0): querying JCDecaux.");
                return await FetchStationsFromJcDecauxAsync(contract);
            }

            if (_cache.TryGetValue(cacheKey, out List<Station>? cached) && cached is not null)
            {
                _logger.LogInformation("[Cache] HIT stations '{Contract}' ({Count} stations)", contract, cached.Count);
                return cached;
            }

            // Only one request refreshes a given contract; the others wait and then read the cache.
            var gate = StationLocks.GetOrAdd(cacheKey, _ => new SemaphoreSlim(1, 1));
            await gate.WaitAsync();
            try
            {
                if (_cache.TryGetValue(cacheKey, out cached) && cached is not null)
                {
                    _logger.LogInformation("[Cache] HIT stations '{Contract}' (refreshed by a concurrent request)", contract);
                    return cached;
                }

                _logger.LogInformation("[Cache] MISS stations '{Contract}': querying JCDecaux", contract);
                var stations = await FetchStationsFromJcDecauxAsync(contract);

                _cache.Set(cacheKey, stations, _stationsTtl);
                _logger.LogInformation("[Cache] Stored {Count} stations for '{Contract}' for {Ttl} s", stations.Count, contract, _stationsTtl.TotalSeconds);
                return stations;
            }
            finally
            {
                gate.Release();
            }
        }

        // City name -> JCDecaux contract name (same name by default, override in JcDecaux:Contracts).
        private string ResolveContract(string city)
        {
            string contract = _config[$"JcDecaux:Contracts:{city}"] ?? city;
            _logger.LogInformation("[Itinerary] City '{City}' -> JCDecaux contract '{Contract}'", city, contract);
            return contract;
        }

        private async Task<List<Station>> FetchStationsFromJcDecauxAsync(string contract)
        {
            var stopwatch = Stopwatch.StartNew();
            string url = $"{_jcDecauxBaseUrl}/stations?contract={Uri.EscapeDataString(contract)}&apiKey={Uri.EscapeDataString(_jcDecauxApiKey)}";

            using var response = await _httpClient.GetAsync(url);
            await EnsureSuccessAsync(response, $"JCDecaux stations (contract '{contract}')",
                "A 404 usually means the contract name is wrong: add the city to JcDecaux:Contracts in appsettings.json.");

            // JCDecaux v1 JSON matches the Station contract (see its [JsonPropertyName] attributes).
            var stations = await response.Content.ReadFromJsonAsync<List<Station>>();
            if (stations is null || stations.Count == 0)
                throw new InvalidOperationException($"JCDecaux returned no stations for contract '{contract}'.");

            _logger.LogInformation("[JCDecaux] {Count} stations fetched for '{Contract}' in {Elapsed} ms", stations.Count, contract, stopwatch.ElapsedMilliseconds);
            return stations;
        }

        // ---------------------------------------------------------------- directions

        private async Task<RouteLeg> CallOrsDirectionsAsync(Position start, Position end, string profile)
        {
            string type = profile == "foot-walking" ? "WALK" : "BIKE";
            _logger.LogInformation("[ORS] Directions {Type} ({Profile}): [{StartLat}, {StartLng}] -> [{EndLat}, {EndLng}]",
                type, profile, start.Latitude, start.Longitude, end.Latitude, end.Longitude);
            var stopwatch = Stopwatch.StartNew();

            var requestBody = new
            {
                coordinates = new[]
                {
                    new[] { start.Longitude, start.Latitude },
                    new[] { end.Longitude, end.Latitude },
                }
            };

            using var request = new HttpRequestMessage(HttpMethod.Post, $"{_orsDirectionsUrl}/v2/directions/{profile}/geojson");
            if (!string.IsNullOrWhiteSpace(_orsApiKey))
                request.Headers.TryAddWithoutValidation("Authorization", _orsApiKey);
            request.Content = JsonContent.Create(requestBody);

            using var response = await _httpClient.SendAsync(request);
            await EnsureSuccessAsync(response, $"OpenRouteService directions ({profile})");

            var json = await response.Content.ReadFromJsonAsync<JsonObject>();
            var feature = json?["features"]?.AsArray().FirstOrDefault();
            var summary = feature?["properties"]?["summary"];

            if (summary is null)
                throw new InvalidOperationException($"OpenRouteService returned no route summary for profile '{profile}' (no route found between the two points?).");

            var leg = new RouteLeg
            {
                Type = type,
                DistanceMeter = summary["distance"]?.GetValue<double>() ?? 0,
                DistanceSec = summary["duration"]?.GetValue<double>() ?? 0,
                GeometryGeoJson = feature?["geometry"]?.ToJsonString()
            };

            _logger.LogInformation("[ORS] {Type}: {Distance:F0} m, {Duration:F0} s in {Elapsed} ms",
                type, leg.DistanceMeter, leg.DistanceSec, stopwatch.ElapsedMilliseconds);
            return leg;
        }

        // ---------------------------------------------------------------- helpers

        private async Task EnsureSuccessAsync(HttpResponseMessage response, string operation, string? hint = null)
        {
            if (response.IsSuccessStatusCode)
                return;

            string body = await response.Content.ReadAsStringAsync();
            _logger.LogError("[{Operation}] HTTP {Status} {Reason}. Response body: {Body}{Hint}",
                operation, (int)response.StatusCode, response.ReasonPhrase, body, hint is null ? "" : $" | Hint: {hint}");
            throw new HttpRequestException($"{operation} failed with HTTP {(int)response.StatusCode}: {body}");
        }

        private static double CalculateDistanceKm(Position p1, Position p2)
        {
            const double EarthRadiusKm = 6371.0;
            double dLat = ToRadians(p2.Latitude - p1.Latitude);
            double dLon = ToRadians(p2.Longitude - p1.Longitude);

            double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) + Math.Cos(ToRadians(p1.Latitude)) * Math.Cos(ToRadians(p2.Latitude)) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);

            double c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
            return EarthRadiusKm * c;
        }

        private static double ToRadians(double degrees) => degrees * Math.PI / 180.0;
    }
}