using CoreWCF;
using CoreWCF.Configuration;
using TrackingServer;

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
        builder.Services.AddSingleton<TrackingPublisher>();
        builder.Services.AddTransient<TrackingService>();
        builder.Services.AddHostedService<TrackingCleanupService>();

        var app = builder.Build();

        app.UseServiceModel(serviceBuilder =>
        {
            serviceBuilder.AddService<TrackingService>();
            serviceBuilder.AddServiceWebEndpoint<TrackingService, ITrackingContract>(new WebHttpBinding(), "/");
        });

        app.Run();
    }
}
