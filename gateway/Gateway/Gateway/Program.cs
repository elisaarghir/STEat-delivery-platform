using CoreWCF;
using CoreWCF.Configuration;
using gateway;
using System.Net;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.UseUrls(builder.Configuration["URL:base"]
    ?? throw new InvalidOperationException("URL:base manquant dans appsettings"));
builder.WebHost.ConfigureKestrel(options => options.AllowSynchronousIO = true);

var settings = builder.Configuration.GetSection("Gateway").Get<GatewaySettings>()
    ?? throw new InvalidOperationException("Section Gateway manquante dans appsettings");

builder.Services.AddSingleton(settings);
builder.Services.AddSingleton(new HttpClient(new HttpClientHandler
{
    AllowAutoRedirect = false,                              // les redirections sont renvoyées au navigateur
    AutomaticDecompression = DecompressionMethods.None,     // on laisse passer le contenu tel quel
    UseCookies = false
}));

builder.Services.AddTransient<GatewayService>();
builder.Services.AddServiceModelServices();
builder.Services.AddServiceModelWebServices();

var app = builder.Build();

app.UseServiceModel(serviceBuilder =>
{
    serviceBuilder.AddService<GatewayService>();
    serviceBuilder.AddServiceWebEndpoint<GatewayService, IGatewayContract>(
        new WebHttpBinding
        {
            TransferMode = TransferMode.Streamed,
            MaxReceivedMessageSize = long.MaxValue,
            ContentTypeMapper = new RawContentTypeMapper()
        },
        "");
});

app.Run();