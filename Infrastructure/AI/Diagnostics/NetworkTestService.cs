using System.Net.Http;

namespace ChatSimproAI.Services
{
    public class NetworkTestService
    {
        public async Task<string> TestAsync()
        {
            try
            {
                using var handler = new HttpClientHandler
                {
                    UseProxy = false
                };

                using var client = new HttpClient(handler)
                {
                    Timeout = TimeSpan.FromSeconds(15)
                };

                string url = "http://127.0.0.1:1234/v1/models";

                using var response = await client.GetAsync(url);

                string content = await response.Content.ReadAsStringAsync();

                return $"HTTP: {(int)response.StatusCode}\n{content}";
            }
            catch (Exception ex)
            {
                return $"ERROR:\n{ex}\n\nCAUSA:\n{ex.GetBaseException().Message}";
            }
        }
    }
}
