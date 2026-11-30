using CoreWCF;
using CoreWCF.Web;
using DeliveryService.Shared;
using Microsoft.Extensions.Configuration;
using System.Runtime.Serialization.Json;

namespace DeliveryServer;

[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall, IncludeExceptionDetailInFaults = true)] // TODO: remove IncludeExceptionDetailInFaults once debugged
public class DeliveryService : IDeliveryService
{
    private static readonly HttpClient Http = new();
    private static readonly HttpClient DemoHttp = new() { Timeout = TimeSpan.FromMinutes(3) };

    private readonly Uri _quoteUrl;
    private readonly Uri _ordersUrl;

    public DeliveryService(IConfiguration config)
    {
        try
        {
            _quoteUrl = GetUrl(config, "Services:QuoteUrl");
            _ordersUrl = GetUrl(config, "Services:OrdersUrl");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Core] Configuration error: {ex.Message}");
            throw;
        }
    }

    public async Task<DeliveryQuote> AskForDelivery(DeliveryRequest request)
    {
        try
        {
            // 1. Ask the quote service to generate the quote.
            Uri quoteEndpoint = new Uri(_quoteUrl, "quotes");
            var quote = await PostAsync<QuoteRequest, DeliveryQuote>(quoteEndpoint, new QuoteRequest
            {
                Items = request.Items,
                RestaurantAddress = request.RestaurantAddress,
                UserAddress = request.UserAddress,
                PreparationTimeMinutes = request.PreparationTimeMinutes,
                RequestedDeliveryTime = request.RequestedDeliveryTime
            });

            // 2. Ask the order service to create the order from that quote.
            // Uri newOrderEndpoint = new Uri(_ordersUrl, "orders");
            // await PostAsync<NewOrderRequest, DeliveryOrder>(newOrderEndpoint, new NewOrderRequest
            // {
            //     UserAddress = request.UserAddress.ToString(),
            //     RestaurantAddress = request.RestaurantAddress.ToString(),
            //     Distance = quote.DistanceMeters,
            //     Price = (double)quote.Price
            // });

            // 3. Return the quote to the client.
            return quote;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Core] AskForDelivery failed: {ex}");
            throw;
        }
    }

    public async Task<DeliveryOrder> AcceptQuote(string quoteId)
    {
        using var response = await Http.PostAsync(new Uri(_quoteUrl, $"quotes/{quoteId}/accept"), null);
        if (!response.IsSuccessStatusCode)
            throw new WebFaultException<string>((await response.Content.ReadAsStringAsync()).Trim('"'), response.StatusCode);

        await using var reply = await response.Content.ReadAsStreamAsync();
        var quote = (DeliveryQuote)new DataContractJsonSerializer(typeof(DeliveryQuote)).ReadObject(reply)!;

        return await PostAsync<NewOrderRequest, DeliveryOrder>(new Uri(_ordersUrl, "orders"), new NewOrderRequest
        {
            UserAddress = quote.UserAddress.ToString(),
            RestaurantAddress = quote.RestaurantAddress.ToString(),
            Distance = quote.DistanceMeters,
            Price = (double)quote.Price,
            RestaurantLocation = quote.RestaurantAddress,
            UserLocation = quote.UserAddress,
            EstimatedDeliveryMinutes = quote.EstimatedDeliveryMinutes,
            RequestedDeliveryTime = quote.RequestedDeliveryTime
        });
    }

    public Task<DeliveryOrder> GetDelivery(string id) =>
        ForwardToOrdersAsync(Http, HttpMethod.Get, $"orders/{Uri.EscapeDataString(id)}");

    public Task<DeliveryOrder> RunDemoDelivery(string id, string readyAt) =>
        ForwardToOrdersAsync(DemoHttp, HttpMethod.Post,
            $"orders/{Uri.EscapeDataString(id)}/demo?readyAt={Uri.EscapeDataString(readyAt ?? "")}");

    private async Task<DeliveryOrder> ForwardToOrdersAsync(HttpClient http, HttpMethod method, string path)
    {
        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(new HttpRequestMessage(method, new Uri(_ordersUrl, path)));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new WebFaultException<string>("The PS7 Order service is unreachable.", System.Net.HttpStatusCode.BadGateway);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
                throw new WebFaultException<string>((await response.Content.ReadAsStringAsync()).Trim('"'), response.StatusCode);

            await using var reply = await response.Content.ReadAsStreamAsync();
            return (DeliveryOrder)new DataContractJsonSerializer(typeof(DeliveryOrder)).ReadObject(reply)!;
        }
    }

    private static Uri GetUrl(IConfiguration configuration, string key) =>
        new(configuration[key] ?? throw new InvalidOperationException($"{key} is missing in appsettings.json"));

    private static async Task<TResponse> PostAsync<TRequest, TResponse>(Uri url, TRequest body)
    {
        using var buffer = new MemoryStream();
        new DataContractJsonSerializer(typeof(TRequest)).WriteObject(buffer, body);

        using var content = new ByteArrayContent(buffer.ToArray());
        content.Headers.ContentType = new("application/json");

        using var response = await Http.PostAsync(url, content);
        if (!response.IsSuccessStatusCode)
        {
            string error = await response.Content.ReadAsStringAsync();
            if ((int)response.StatusCode is >= 400 and < 500)
                throw new WebFaultException<string>(error.Trim('"'), response.StatusCode);
            throw new HttpRequestException($"{url} returned {(int)response.StatusCode}: {error}");
        }

        await using var reply = await response.Content.ReadAsStreamAsync();
        return (TResponse)new DataContractJsonSerializer(typeof(TResponse)).ReadObject(reply)!;
    }
}