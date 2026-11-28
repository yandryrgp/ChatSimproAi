using System.Net.Http;

namespace ChatSimproAI.Services;

public sealed class NetworkTestService
{
    private readonly string _modelsEndpoint;

    public NetworkTestService(string baseUrl)
    {
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri))
            throw new ArgumentException("La URL base no es válida.", nameof(baseUrl));

        _modelsEndpoint = $"{baseUrl.TrimEnd('/')}/models";
    }

    public async Task<string> TestAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var handler = new HttpClientHandler { UseProxy = false };
            using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(15) };
            using var response = await client.GetAsync(_modelsEndpoint, cancellationToken);
            string content = await response.Content.ReadAsStringAsync(cancellationToken);
            return $"HTTP: {(int)response.StatusCode}\n{content}";
        }
        catch (Exception ex)
        {
            return $"ERROR:\n{ex}\n\nCAUSA:\n{ex.GetBaseException().Message}";
        }
    }
}