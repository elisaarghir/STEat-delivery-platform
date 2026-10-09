using System.Text.Json.Nodes;
using System.Globalization;
using System.Net.Http.Json;

namespace Itenerary
{
    public class ItineraryService : IItineraryContract
    {
        private readonly HttpClient _httpClient;
        private readonly ILogger<ItineraryService> _logger;
        private readonly IConfiguration _config;

        private readonly string _url;
        private readonly string _apiKey;

        public ItineraryService(HttpClient httpClient, ILogger<ItineraryService> logger, IConfiguration config  )
        {
            _httpClient = httpClient;
            _logger = logger;
            _config = config;

            _url = _config["Proxy:BaseUrl"] ?? "http://localhost:8080";
            _apiKey = _config["OpenRouteService:ApiKey"] ?? string.Empty;
        }

        public async Task<ItineraryResponse> GetItineraryByAddress(string originAdd, string destinationAdd, string city)
        {
            _logger.LogInformation("Calculating route from '{Origin}' to '{Dest}' in '{City}'",originAdd, destinationAdd,city);

            var originTask = PositionCodeAddressAsync(originAdd, city);
            var destTask = PositionCodeAddressAsync(destinationAdd, city);

            await Task.WhenAll(originTask, destTask);

            Position origin = await originTask;
            Position destination = await destTask;

            return await GetItineraryByCoords(origin.Latitude, origin.Longitude, destination.Latitude, destination.Longitude, city);
        }

        public async Task<ItineraryResponse> GetItineraryByCoords(double originLat, double originLong, double destlat, double destlong, string city)
        {
            var origin = new Position(originLat, originLong);
            var destination = new Position(destlat, destlong);

            List<Station> stations = await FetchStationsFromProxyAsync(city);

            Station? startStation = stations
                .Where(s => s.Status == "OPEN" && s.AvailableBikes > 0)
                .OrderBy(s=>CalculateDistanceKm(origin,s.Position))
                .FirstOrDefault();

            Station? endStation = stations
                .Where(s => s.Status == "OPEN" && s.AvailableBikeStands > 0)
                .OrderBy(s => CalculateDistanceKm(destination, s.Position))
                .FirstOrDefault();
            if (startStation == null ||endStation  == null || startStation.Number == endStation.Number)
            {
                _logger.LogInformation("No suitable bike stations found. Falling back to direct walk.");
                var directWalkLeg = await CallOrsDirectionsAsync(origin, destination, "foot-walking");
                return new ItineraryResponse { Legs = { directWalkLeg } };
            }
            var leg1 = await CallOrsDirectionsAsync(origin, startStation.Position, "foot-walking");

            var leg2 = await CallOrsDirectionsAsync(startStation.Position, endStation.Position, "cycling-regular");

            var leg3 = await CallOrsDirectionsAsync(endStation.Position, destination, "foot-walking");
            
            double totalBikeDuration = leg1.DistanceSec + leg2.DistanceSec + leg3.DistanceSec;

            var directWalk = await CallOrsDirectionsAsync(origin, destination, "foot-walking");
            if(directWalk.DistanceSec < totalBikeDuration)
            {
                _logger.LogInformation("Direct walking is faster ({WalkSec}s vs {BikeSec}s).",directWalk.DistanceSec,totalBikeDuration);
                return new ItineraryResponse { Legs = { directWalk } };
            }

            return new ItineraryResponse
            {
                StartStation = startStation,
                EndStation = endStation,
                Legs = new List<RouteLeg> { leg1, leg2, leg3 }
            };
        }

        private async Task<Position> PositionCodeAddressAsync(string address, string city)
        {
            string fullQuery = $"{address},{city}";
            string url = $"https://api.openrouteservice.org/geocode/search?api_key={_apiKey}&text={Uri.EscapeDataString(fullQuery)}&size=1";

            var response = await _httpClient.GetFromJsonAsync<JsonObject>(url);
            
            var coords = response?["features"]?[0]?["geometry"]?["coordinates"]?.AsArray();

            if(coords == null || coords.Count < 2)
            {
                throw new ArgumentException($"Address could not be found : '{fullQuery}'");
            }

            double lng = coords[0]!.GetValue<double>(); 
            double lat = coords[1]!.GetValue<double>(); 

            return new Position(lat, lng); 

        }

        private async Task<List<Station>> FetchStationsFromProxyAsync(string city)
        {
            string url = $"{_url}/stations?city={Uri.EscapeDataString(city)}";
            var stations = await _httpClient.GetFromJsonAsync<List<Station>>(url);
            
            return stations ?? new List<Station>();
        }

        private static double CalculateDistanceKm(Position p1, Position p2) {
            const double EarthRadiusKm = 6371.0;
            double dLat= ToRadians(p2.Latitude - p1.Latitude);
            double dLon = ToRadians(p2.Longitude - p1.Longitude);

            double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) + Math.Cos(ToRadians(p1.Latitude))*Math.Cos(ToRadians(p2.Latitude)) * Math.Sin(dLon/2)*Math.Sin(dLon/2);

            double c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1-a));
            return EarthRadiusKm * c;
        }

        private static double ToRadians(double degrees) => degrees * Math.PI / 180.0;

        private async Task<RouteLeg> CallOrsDirectionsAsync(Position start, Position end, string profile)
        {
            
            string url = $"https://api.openrouteservice.org/v2/directions/{profile}/geojson";
            var requestBody = new
            {
                coordinates = new[]
                {
                    new[] {start.Longitude, start.Latitude },
                    new[] {end.Longitude, end.Latitude},
                }
            };
            
            var request = new HttpRequestMessage(HttpMethod.Post, url);
            if (string.IsNullOrWhiteSpace(_apiKey))
            {
                Console.WriteLine("ERREUR : _apiKey est null ou vide !");
            }
            else
            {
                request.Headers.TryAddWithoutValidation("Authorization", _apiKey);
            }

            Console.WriteLine("Call Directions");

            request.Content = JsonContent.Create(requestBody);
            Console.WriteLine("Sending direction request");
            var response = await _httpClient.SendAsync(request);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadFromJsonAsync<JsonObject>();
            var summary = json?["features"]?[0]?["properties"]?["summary"];
            return new RouteLeg
            {
                Type = profile == "foot-walking" ? "WALK" : "BIKE",
                DistanceMeter = summary?["distance"]?.GetValue<double>() ?? 0,
                DistanceSec = summary?["duration"]?.GetValue<double>() ?? 0,
                GeometryGeoJson = json?["features"]?[0]?["geometry"]?.ToJsonString()
            };
        }
    }
}
