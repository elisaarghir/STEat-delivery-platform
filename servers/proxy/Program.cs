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

        builder.WebHost.UseUrls(baseUrl);   // where the proxy listens

        builder.Services.AddServiceModelServices();
        builder.Services.AddTransient<ProxyService>();

        WebApplication app = builder.Build();

        app.UseServiceModel(serviceBuilder =>
        {
            var binding = new BasicHttpBinding
            {
                MaxReceivedMessageSize = 10 * 1024 * 1024
            };

            serviceBuilder.AddService<ProxyService>();
            serviceBuilder.AddServiceEndpoint<ProxyService, IProxyContract>(binding, "/");
        });

        app.Run();
    }
}