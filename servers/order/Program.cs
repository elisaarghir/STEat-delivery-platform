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
        builder.Services.AddSingleton<OrderPublisher>();
        builder.Services.AddTransient<OrderService>();

        var app = builder.Build();

        app.UseServiceModel(serviceBuilder =>
        {
            serviceBuilder.AddService<OrderService>();
            serviceBuilder.AddServiceWebEndpoint<OrderService, IOrderContract>(new WebHttpBinding(), "/");
        });

        app.Run();
    }
}
