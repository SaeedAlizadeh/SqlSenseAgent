using System;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

public class GeminiClient
{
    private readonly HttpClient _httpClient;
    private readonly string _apiKey;

    public GeminiClient()
    {
        _apiKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY") ?? "";
        _httpClient = new HttpClient();
    }

    public bool HasApiKey => !string.IsNullOrWhiteSpace(_apiKey);

    public async Task<string> GenerateContentAsync(string prompt)
    {
        if (!HasApiKey)
        {
            throw new InvalidOperationException("GEMINI_API_KEY environment variable is not set.");
        }

        var url = $"https://generativelanguage.googleapis.com/v1beta/models/gemini-2.5-flash:generateContent?key={_apiKey}";
        
        var requestBody = new
        {
            contents = new[]
            {
                new
                {
                    parts = new[]
                    {
                        new { text = prompt }
                    }
                }
            }
        };

        var json = JsonSerializer.Serialize(requestBody);
        var content = new StringContent(json, Encoding.UTF8, "application/json");

        var response = await _httpClient.PostAsync(url, content);
        response.EnsureSuccessStatusCode();

        var responseJson = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(responseJson);
        
        try
        {
            var text = doc.RootElement
                .GetProperty("candidates")[0]
                .GetProperty("content")
                .GetProperty("parts")[0]
                .GetProperty("text")
                .GetString();
            return text ?? "";
        }
        catch (Exception ex)
        {
            throw new Exception($"Failed to parse Gemini response: {ex.Message}. Response: {responseJson}");
        }
    }
}
