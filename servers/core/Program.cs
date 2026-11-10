using CoreWCF;
using CoreWCF.Configuration;

namespace DeliveryServer;

public class Program
{
    static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        string baseUrl = builder.Configuration["URL:base"]
            ?? throw new InvalidOperationException("URL:base is missing in appsettings.json");

        builder.WebHost.UseUrls(baseUrl);
        builder.Services.AddTransient<DeliveryService>();

        builder.Services.AddServiceModelServices()
                        .AddServiceModelWebServices();

        var app = builder.Build();

        app.UseServiceModel(serviceBuilder =>
        {
            serviceBuilder.AddService<DeliveryService>();
            serviceBuilder.AddServiceWebEndpoint<DeliveryService, IDeliveryService>(new WebHttpBinding(), "/");
        });

        app.Run();
    }
}