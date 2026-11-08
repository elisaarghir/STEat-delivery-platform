using ItineraryServer;
using CoreWCF.Configuration;
using CoreWCF;

public class Program
{
    static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        string baseUrl = builder.Configuration["URL:base"]
            ?? throw new InvalidOperationException("URL:base is missing in appsettings.json");

        builder.WebHost.UseUrls(baseUrl);

        builder.Services.AddServiceModelServices().AddServiceModelWebServices();
        builder.Services.AddMemoryCache();
        builder.Services.AddHttpClient();
        builder.Services.AddTransient<ItineraryService>();

        var app = builder.Build();

        app.UseServiceModel(serviceBuilder =>
        {
            serviceBuilder.AddService<ItineraryService>();
            serviceBuilder.AddServiceWebEndpoint<ItineraryService, IItineraryContract>(
                new WebHttpBinding(), "/itinerary");
        });
        

        app.Run();

    }
}

