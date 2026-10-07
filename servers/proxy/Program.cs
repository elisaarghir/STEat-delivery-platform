using CoreWCF;
using CoreWCF.Configuration;
using proxy;

public class Program
{
    static void Main(string[] args)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

        string baseUrl = builder.Configuration["URL:base"]
            ?? throw new InvalidOperationException("URL:base is missing in appsettings.json");

        builder.WebHost.UseUrls(baseUrl);

        builder.Services.AddServiceModelServices()
                        .AddServiceModelWebServices();
        builder.Services.AddHttpClient();
        builder.Services.AddTransient<ProxyService>();

        WebApplication app = builder.Build();

        app.UseServiceModel(serviceBuilder =>
        {
            serviceBuilder.AddService<ProxyService>();
            serviceBuilder.AddServiceWebEndpoint<ProxyService, IProxyContract>(new WebHttpBinding(), "/");
        });

        app.Run();
    }
}