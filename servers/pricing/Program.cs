using CoreWCF;
using CoreWCF.Configuration;
using PricingServer;

public class Program
{
    static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        string baseUrl = builder.Configuration["URL:base"] ?? throw new InvalidOperationException("URL:base is missing in appsettings.json.");
        var settings = builder.Configuration.GetSection("Pricing").Get<PricingSettings>() ?? throw new InvalidOperationException("Pricing settings are missing.");

        builder.WebHost.UseUrls(baseUrl);

        builder.Services.AddServiceModelServices().AddServiceModelWebServices();
        builder.Services.AddSingleton(settings);
        builder.Services.AddTransient<PricingService>();

        var app = builder.Build();

        app.UseServiceModel(serviceBuilder =>
        {
            serviceBuilder.AddService<PricingService>();
            serviceBuilder.AddServiceWebEndpoint<PricingService, IPricingContract>(new WebHttpBinding(), "/");
        });

        app.Run();
    }
}
