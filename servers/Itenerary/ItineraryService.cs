using CoreWCF;
using DeliveryService.Shared;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;

namespace ItineraryServer
{
    [ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall, IncludeExceptionDetailInFaults = true)] // TODO: remove IncludeExceptionDetailInFaults once debugged
    public class ItineraryService : IItineraryContract
    {
        private readonly HttpClient _httpClient;
        private readonly ILogger<ItineraryService> _logger;
        private readonly IConfiguration _config;
        private readonly string _cacheBaseUrl;

        public ItineraryService(HttpClient httpClient, ILogger<ItineraryService> logger, IConfiguration config)
        {
            _httpClient = httpClient;
            _logger = logger;
            _config = config;
            _cacheBaseUrl = (config["CacheServer:BaseUrl"] ?? "http://localhost:8007").TrimEnd('/');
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

        // ---------------------------------------------------------------- geocoding (via cache server)

        private async Task<Position> GeocodeAsync(Address address)
        {
            if (address.HasCoordinates())
                return new Position(address.Latitude.GetValueOrDefault(), address.Longitude.GetValueOrDefault());
            string text = address.ToString();
            using var response = await _httpClient.GetAsync($"{_cacheBaseUrl}/geocode?text={Uri.EscapeDataString(text)}");

            if (response.StatusCode == HttpStatusCode.NotFound)
                throw new ArgumentException($"Address could not be found: '{text}'");

            await EnsureSuccessAsync(response, "Cache geocode");
            var position = await response.Content.ReadFromJsonAsync<Position>()
                ?? throw new InvalidOperationException($"Cache returned no position for '{text}'.");

            _logger.LogInformation("[Itinerary] '{Address}' -> [{Lat}, {Lng}]", text, position.Latitude, position.Longitude);
            return position;
        }

        // ---------------------------------------------------------------- stations (via cache server)

        private async Task<List<Station>> GetStationsAsync(string city)
        {
            string contract = ResolveContract(city);
            using var response = await _httpClient.GetAsync($"{_cacheBaseUrl}/stations?contract={Uri.EscapeDataString(contract)}");
            await EnsureSuccessAsync(response, $"Cache stations (contract '{contract}')",
                "A 404 means the contract name is wrong: add the city to JcDecaux:Contracts in appsettings.json.");

            var stations = await response.Content.ReadFromJsonAsync<List<Station>>();
            if (stations is null || stations.Count == 0)
                throw new InvalidOperationException($"Cache returned no stations for contract '{contract}'.");

            return stations;
        }

        // City name -> JCDecaux contract name (same name by default, override in JcDecaux:Contracts).
        private string ResolveContract(string city)
        {
            string contract = _config[$"JcDecaux:Contracts:{city}"] ?? city;
            _logger.LogInformation("[Itinerary] City '{City}' -> JCDecaux contract '{Contract}'", city, contract);
            return contract;
        }

        // ---------------------------------------------------------------- directions (via cache server)

        private async Task<RouteLeg> CallOrsDirectionsAsync(Position start, Position end, string profile)
        {
            var request = new DirectionsRequest
            {
                Profile = profile,
                Start = new GeoPoint(start.Latitude, start.Longitude),
                End = new GeoPoint(end.Latitude, end.Longitude)
            };

            using var response = await _httpClient.PostAsJsonAsync($"{_cacheBaseUrl}/directions", request);
            await EnsureSuccessAsync(response, $"Cache directions ({profile})");

            var reply = await response.Content.ReadFromJsonAsync<DirectionsReply>()
                ?? throw new InvalidOperationException($"Cache returned no route for profile '{profile}'.");

            var leg = new RouteLeg
            {
                Type = profile == "foot-walking" ? "WALK" : "BIKE",
                DistanceMeter = reply.DistanceMeters,
                DistanceSec = reply.DurationSeconds,
                GeometryGeoJson = reply.GeometryGeoJson
            };

            _logger.LogInformation("[Itinerary] {Type}: {Distance:F0} m, {Duration:F0} s", leg.Type, leg.DistanceMeter, leg.DistanceSec);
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
