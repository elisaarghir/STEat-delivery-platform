using System.Text.Json;

namespace DeliveryService.Shared;

// Each service owns its files; API responses keep their existing format.
public sealed class JsonFile<T>
{
    private readonly string path;
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public JsonFile(string name)
    {
        string? directory = Environment.GetEnvironmentVariable("PS7_DATA_DIR");
        if (string.IsNullOrWhiteSpace(directory))
        {
            var root = new DirectoryInfo(AppContext.BaseDirectory);
            while (root.Parent != null && !File.Exists(Path.Combine(root.FullName, "services.json"))) root = root.Parent;
            directory = Path.Combine(File.Exists(Path.Combine(root.FullName, "services.json"))
                ? root.FullName : AppContext.BaseDirectory, "data");
        }
        Directory.CreateDirectory(directory);
        path = Path.Combine(directory, name + ".json");
    }

    public List<T> Load(string? initialFile = null)
    {
        if (File.Exists(path)) return Read(path);
        if (initialFile == null) return [];

        var initialValues = Read(Path.Combine(AppContext.BaseDirectory, initialFile));
        Save(initialValues);
        return initialValues;
    }

    private static List<T> Read(string path) =>
        JsonSerializer.Deserialize<List<T>>(File.ReadAllText(path), Options)
        ?? throw new InvalidDataException($"Invalid JSON data: {path}");

    public void Save(IEnumerable<T> values)
    {
        string temporary = path + ".tmp";
        using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            JsonSerializer.Serialize(stream, values.ToList(), Options);
            stream.Flush(true);
        }
        File.Move(temporary, path, true);
    }
}
