
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;

namespace ChatSimproAI.Services
{
    public sealed class LMStudioService : IDisposable
    {
        private readonly HttpClient _http;
        private readonly string _baseUrl;
        private string _model = string.Empty;
        private IReadOnlyList<string> _availableModels = Array.Empty<string>();
        private readonly double _temperature;

        public string Model => _model;
        public IReadOnlyList<string> AvailableModels => _availableModels;

        public LMStudioService(
            string baseUrl,
            double temperature)
        {
            _baseUrl = baseUrl.TrimEnd('/');
            _temperature = temperature;

            var handler = new HttpClientHandler
            {
                UseProxy = false
            };

            _http = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromMinutes(5)
            };
        }

        // ==========================================
        // PROBAR CONEXIÓN
        // ==========================================

        public async Task<string> TestConnectionAsync(
            CancellationToken cancellationToken = default)
        {
            using var response = await _http.GetAsync(
                $"{_baseUrl}/models",
                cancellationToken);

            string content = await response.Content.ReadAsStringAsync(
                cancellationToken);

            if (!response.IsSuccessStatusCode)
                throw new Exception(content);

            using var json = JsonDocument.Parse(content);

            if (!json.RootElement.TryGetProperty("data", out var models) ||
                models.ValueKind != JsonValueKind.Array)
            {
                throw new InvalidOperationException(
                    "La respuesta de LM Studio no contiene una lista válida de modelos.");
            }

            var availableModels = models.EnumerateArray()
                .Where(item => item.TryGetProperty("id", out var id) &&
                               id.ValueKind == JsonValueKind.String)
                .Select(item => item.GetProperty("id").GetString())
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Cast<string>()
                .ToList();

            if (availableModels.Count == 0)
                throw new InvalidOperationException("LM Studio no tiene modelos cargados.");

            // LM Studio devuelve los modelos disponibles/cargados en el servidor.
            // La aplicación utiliza automáticamente el primero de la lista y no
            // depende de un identificador escrito en appsettings.
            _availableModels = availableModels.AsReadOnly();
            _model = _availableModels[0];

            return _model;
        }

        // ==========================================
        // ENVIAR MENSAJE A LM STUDIO
        // ==========================================

        public async Task<string> SendAsync(
            List<(string Role, string Content)> messages,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(_model))
                throw new Exception("No hay un modelo configurado.");

            cancellationToken.ThrowIfCancellationRequested();

            var request = new
            {
                model = _model,

                messages = messages.Select(m => new
                {
                    role = m.Role,
                    content = m.Content
                }).ToList(),

                temperature = _temperature,
                stream = false
            };

            using var response = await _http.PostAsJsonAsync(
                $"{_baseUrl}/chat/completions",
                request,
                cancellationToken);

            string result = await response.Content.ReadAsStringAsync(
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                throw new Exception(
                    $"HTTP {(int)response.StatusCode}: {result}");
            }

            using var json = JsonDocument.Parse(result);

            return json.RootElement
                .GetProperty("choices")[0]
                .GetProperty("message")
                .GetProperty("content")
                .GetString() ?? "Sin respuesta del modelo.";
        }

        public void Dispose()
        {
            _http.Dispose();
        }
    }
}
