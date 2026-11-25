using CacheServer;
using CoreWCF;
using CoreWCF.Configuration;

public class Program
{
    static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        string baseUrl = builder.Configuration["URL:base"]
            ?? throw new InvalidOperationException("URL:base is missing in appsettings.json");

        builder.WebHost.UseUrls(baseUrl);

        CacheSettings settings = CacheSettings.FromConfiguration(builder.Configuration);

        builder.Services.AddServiceModelServices()
                        .AddServiceModelWebServices();
        builder.Services.AddSingleton(settings);
        builder.Services.AddHttpClient();
        builder.Services.AddTransient<CacheService>();
        builder.Services.AddHostedService<CacheCleanupService>();

        var app = builder.Build();

        app.UseServiceModel(serviceBuilder =>
        {
            serviceBuilder.AddService<CacheService>();
            serviceBuilder.AddServiceWebEndpoint<CacheService, ICacheContract>(new WebHttpBinding(), "/");
        });

        app.Logger.LogInformation("[Cache] TTL stations {Stations} s, geocode {Geocode} h, directions {Directions} min",
            settings.StationsTtl.TotalSeconds, settings.GeocodeTtl.TotalHours, settings.DirectionsTtl.TotalMinutes);

        app.Run();
    }
}
