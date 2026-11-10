using CoreWCF;
using CoreWCF.Configuration;
using CourierServer;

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
        builder.Services.AddTransient<CourierService>();

        var app = builder.Build();

        app.UseServiceModel(serviceBuilder =>
        {
            serviceBuilder.AddService<CourierService>();
            serviceBuilder.AddServiceWebEndpoint<CourierService, ICourierContract>(new WebHttpBinding(), "/");
        });

        app.Run();
    }
}
