using System.Net.Http.Headers;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;

namespace Legatus.Server.Ai;

/// <summary>Turns a voice recording into text with Groq's Whisper API (English, Urdu and many more).</summary>
public sealed class Transcriber
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IOptionsMonitor<AiOptions> _options;
    private readonly ProviderKeyVault _keyVault;

    public Transcriber(
        IHttpClientFactory httpClientFactory, IOptionsMonitor<AiOptions> options, ProviderKeyVault keyVault)
    {
        _httpClientFactory = httpClientFactory;
        _options = options;
        _keyVault = keyVault;
    }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_keyVault.ResolveApiKey("Groq", _options.CurrentValue.Groq.ApiKey))
        && !string.IsNullOrWhiteSpace(_options.CurrentValue.Groq.TranscribeModel);

    public async Task<string> TranscribeAsync(IFormFile audio, CancellationToken cancellationToken)
    {
        using var form = new MultipartFormDataContent();
        var file = new StreamContent(audio.OpenReadStream());
        // Browsers send e.g. "audio/webm;codecs=opus", so parse it (a plain constructor would reject the ";codecs" part).
        file.Headers.ContentType = MediaTypeHeaderValue.TryParse(audio.ContentType, out var contentType)
            ? contentType
            : new MediaTypeHeaderValue("audio/webm");
        form.Add(file, "file", audio.FileName);
        form.Add(new StringContent(_options.CurrentValue.Groq.TranscribeModel), "model");

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.groq.com/openai/v1/audio/transcriptions")
        {
            Content = form,
        };
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer", _keyVault.ResolveApiKey("Groq", _options.CurrentValue.Groq.ApiKey));

        HttpClient client = _httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromMinutes(2);
        using HttpResponseMessage response = await client.SendAsync(request, cancellationToken);
        string body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new AiProviderException((int)response.StatusCode, $"Transcription failed: {(body.Length <= 300 ? body : body[..300] + "…")}");
        }

        return JsonNode.Parse(body)?["text"]?.GetValue<string>()?.Trim() ?? "";
    }
}
