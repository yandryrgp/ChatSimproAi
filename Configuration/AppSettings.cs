using System.Text.Json;

namespace ChatSimproAI.Configuration;

public sealed class AppSettings
{
    public AISettings AI { get; set; } = new();
    public List<DataSourceSettings> DataSources { get; set; } = new();

    public static AppSettings Load(string path)
    {
        if (!File.Exists(path))
            return new AppSettings();

        string json = File.ReadAllText(path);
        var settings = JsonSerializer.Deserialize<AppSettings>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? new AppSettings();

        if (!Uri.TryCreate(settings.AI.BaseUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new InvalidOperationException("AI:BaseUrl debe ser una URL HTTP o HTTPS válida.");
        }

        settings.AI.BaseUrl = settings.AI.BaseUrl.TrimEnd('/');
        settings.AI.Model = settings.AI.Model?.Trim() ?? string.Empty;
        settings.AI.Temperature = Math.Clamp(settings.AI.Temperature, 0d, 2d);

        return settings;
    }
}

public sealed class AISettings
{
    public string BaseUrl { get; set; } = "http://127.0.0.1:1234/v1";
    public string Model { get; set; } = string.Empty;
    public double Temperature { get; set; } = 0.2;
}

public sealed class DataSourceSettings
{
    public string Name { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string ConnectionString { get; set; } = string.Empty;
    public bool Enabled { get; set; } = true;
    public bool ReadOnly { get; set; } = true;
}