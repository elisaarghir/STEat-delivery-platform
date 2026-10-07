using Itenerary;
using CoreWCF.Configuration;
using CoreWCF;

public class Program
{
    static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.Services.AddServiceModelServices().AddServiceModelWebServices();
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

