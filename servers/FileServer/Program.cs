using Microsoft.AspNetCore.StaticFiles;



class Program
{
    static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        var app = builder.Build();
        string root = Path.GetFullPath(Path.Combine(app.Environment.ContentRootPath, "files","dist"));
        Directory.CreateDirectory(root);
        string baseUrl = builder.Configuration["URL:base"]
            ?? throw new InvalidOperationException("URL:base is missing in appsettings.json");

        builder.WebHost.UseUrls(baseUrl);

        var mimeTypes = new FileExtensionContentTypeProvider();

        app.MapGet("/{**path}", (string? path) =>
        {

            string urlPath = path ?? "";

            if (!Path.HasExtension(urlPath))
                urlPath = Path.Combine(urlPath, "index.html");

            string fullPath = Path.GetFullPath(Path.Combine(root, urlPath));

            Console.WriteLine(fullPath);

            if (!File.Exists(fullPath))
                return Results.NotFound("404 - Not Found");

            if (!mimeTypes.TryGetContentType(fullPath, out string? contentType))
                contentType = "application/octet-stream";

            return Results.File(fullPath, contentType);
        });

        app.Run();
    }
}
