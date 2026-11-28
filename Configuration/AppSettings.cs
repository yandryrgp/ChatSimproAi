using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using ChatSimproAI.Models.DataSources;

namespace ChatSimproAI.Configuration;

public sealed class AppSettings
{
    public AISettings AI { get; set; } = new();
    public List<DataSourceConfig> DataSources { get; set; } = new();

    public static AppSettings Load(string path)
    {
        if (!File.Exists(path))
            return new AppSettings();

        JsonObject root = JsonNode.Parse(File.ReadAllText(path)) as JsonObject
            ?? new JsonObject();

        string localPath = Path.Combine(
            Path.GetDirectoryName(path) ?? AppContext.BaseDirectory,
            "appsettings.Local.json");

        if (File.Exists(localPath) &&
            JsonNode.Parse(File.ReadAllText(localPath)) is JsonObject local)
        {
            Merge(root, local);
        }

        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        };
        options.Converters.Add(new JsonStringEnumConverter());

        var settings = root.Deserialize<AppSettings>(options) ?? new AppSettings();
        settings.AI ??= new AISettings();
        settings.DataSources ??= new List<DataSourceConfig>();

        if (string.IsNullOrWhiteSpace(settings.AI.BaseUrl) ||
            !Uri.TryCreate(settings.AI.BaseUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new InvalidOperationException("AI:BaseUrl debe ser una URL HTTP o HTTPS válida.");
        }

        settings.AI.BaseUrl = settings.AI.BaseUrl.TrimEnd('/');
        settings.AI.Model = settings.AI.Model?.Trim() ?? string.Empty;
        settings.AI.Temperature = Math.Clamp(settings.AI.Temperature, 0d, 2d);

        return settings;
    }

    private static void Merge(JsonObject target, JsonObject source)
    {
        foreach (var item in source)
        {
            if (item.Value is JsonObject sourceObject &&
                target[item.Key] is JsonObject targetObject)
            {
                Merge(targetObject, sourceObject);
            }
            else
            {
                target[item.Key] = item.Value?.DeepClone();
            }
        }
    }
}

public sealed class AISettings
{
    public string BaseUrl { get; set; } = "http://127.0.0.1:1234/v1";
    public string Model { get; set; } = string.Empty;
    public double Temperature { get; set; } = 0.2;
}
