using CoreWCF;
using CoreWCF.Configuration;
using QuoteServer;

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
        builder.Services.AddTransient<QuoteService>();

        var app = builder.Build();

        app.UseServiceModel(serviceBuilder =>
        {
            serviceBuilder.AddService<QuoteService>();
            serviceBuilder.AddServiceWebEndpoint<QuoteService, IQuoteContract>(new WebHttpBinding(), "/");
        });

        app.Run();
    }
}