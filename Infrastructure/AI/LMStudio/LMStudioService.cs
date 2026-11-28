
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;

namespace ChatSimproAI.Services
{
    public sealed class LMStudioService : IDisposable
    {
        private readonly HttpClient _http;
        private readonly string _baseUrl;
        private readonly string _model;
        private readonly double _temperature;

        public string Model => _model;

        public LMStudioService(
            string baseUrl,
            string model,
            double temperature)
        {
            _baseUrl = baseUrl.TrimEnd('/');
            _model = model;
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

            var models = json.RootElement.GetProperty("data");

            bool exists = models.EnumerateArray().Any(item =>
                string.Equals(
                    item.GetProperty("id").GetString(),
                    _model,
                    StringComparison.OrdinalIgnoreCase));

            if (!exists)
            {
                throw new Exception(
                    $"El modelo configurado '{_model}' no está disponible en LM Studio.");
            }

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
