using Microsoft.AspNetCore.StaticFiles;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

string root = Path.GetFullPath(Path.Combine(app.Environment.ContentRootPath, "files"));
Directory.CreateDirectory(root);

var mimeType = new FileExtensionContentTypeProvider();



app.MapGet("/{**path}", (string? path) =>
{
    string urlPath = path ?? "";
    if (!Path.HasExtension(urlPath))
    {
        urlPath = Path.Combine(urlPath, "index.html");
    }
    string fullPath = Path.GetFullPath(Path.Combine(root, urlPath));

    if (!File.Exists(fullPath))
    {
        return Results.NotFound("404 - Not Found");
    }
    if (!mimeType.TryGetContentType(fullPath, out string? contentType))
    {
        contentType = "application/octet-stream";
    }
    return Results.File(fullPath, contentType);
});

app.Run();
