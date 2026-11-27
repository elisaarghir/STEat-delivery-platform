using CoreWCF;
using CoreWCF.Configuration;
using OrderServer;

public class Program
{
    static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        string baseUrl = builder.Configuration["URL:base"]
            ?? throw new InvalidOperationException("URL:base is missing in appsettings.json");

        builder.WebHost.UseUrls(baseUrl);

        builder.Services.AddServiceModelServices()
                        .AddServiceModelWebServices();
        string courierUrl = builder.Configuration["Services:CourierUrl"]
            ?? throw new InvalidOperationException("Services:CourierUrl is missing in appsettings.json");
        string trackingUrl = builder.Configuration["Services:TrackingUrl"]
            ?? throw new InvalidOperationException("Services:TrackingUrl is missing in appsettings.json");
        string itineraryUrl = builder.Configuration["Services:ItineraryUrl"]
            ?? throw new InvalidOperationException("Services:ItineraryUrl is missing in appsettings.json");

        builder.Services.AddHttpClient<CourierClient>(http =>
        {
            http.BaseAddress = new Uri(courierUrl);
            http.Timeout = TimeSpan.FromSeconds(10);
        });
        builder.Services.AddHttpClient<TrackingClient>(http =>
        {
            http.BaseAddress = new Uri(trackingUrl);
            http.Timeout = TimeSpan.FromSeconds(10);
        });
        builder.Services.AddHttpClient<ItineraryClient>(http =>
        {
            http.BaseAddress = new Uri(itineraryUrl);
            http.Timeout = TimeSpan.FromSeconds(60);
        });

        builder.Services.AddSingleton<OrderPublisher>();
        builder.Services.AddTransient<OrderService>();
        builder.Services.AddHostedService<OrderCleanupService>();
        builder.Services.AddHostedService<OrderExpiryService>();

        var app = builder.Build();

        app.UseServiceModel(serviceBuilder =>
        {
            serviceBuilder.AddService<OrderService>();
            serviceBuilder.AddServiceWebEndpoint<OrderService, IOrderContract>(new WebHttpBinding(), "/");
        });

        app.Run();
    }
}
