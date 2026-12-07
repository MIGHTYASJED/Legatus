using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;

namespace Legatus.Server.Ai;

/// <summary>
/// What the providers have in common: post JSON, check the status, then read the
/// streamed reply. All of them stream with Server-Sent Events: lines that start with "data: ".
/// Each provider only says where to send the request and how to find the text in each event.
/// </summary>
public abstract class AiProviderBase : IAiProvider
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IOptionsMonitor<AiOptions> _options;
    private readonly ProviderKeyVault _keyVault;

    protected AiProviderBase(
        IHttpClientFactory httpClientFactory,
        IOptionsMonitor<AiOptions> options,
        ProviderKeyVault keyVault)
    {
        _httpClientFactory = httpClientFactory;
        _options = options;
        _keyVault = keyVault;
    }

    public abstract string Name { get; }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(ApiKey)
        && !string.IsNullOrWhiteSpace(CurrentOptions.Model);

    protected string ApiKey => _keyVault.ResolveApiKey(Name, CurrentOptions.ApiKey);

    protected int MaxTokens => _options.CurrentValue.MaxTokens;

    public string ModelFor(string tier) => CurrentOptions.ModelFor(tier);

    private ProviderOptions CurrentOptions => Name switch
    {
        "Claude" => _options.CurrentValue.Claude,
        "Gemini" => _options.CurrentValue.Gemini,
        "Groq" => _options.CurrentValue.Groq,
        "OpenRouter" => _options.CurrentValue.OpenRouter,
        _ => throw new InvalidOperationException($"Unknown AI provider '{Name}'."),
    };

    /// <summary>Builds the HTTP request for this provider.</summary>
    protected abstract HttpRequestMessage CreateRequest(string prompt, string model, string apiKey);

    /// <summary>Returns the new text inside one streamed event, or null if the event has none.</summary>
    protected abstract string? ReadText(JsonNode streamEvent);

    public async Task StreamAsync(
        string prompt,
        string tier,
        Func<string, Task> onText,
        CancellationToken cancellationToken,
        string? apiKey = null)
    {
        using HttpRequestMessage request = CreateRequest(prompt, ModelFor(tier), apiKey ?? ApiKey);
        HttpClient client = _httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromMinutes(2);

        using HttpResponseMessage response =
            await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            string body = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new AiProviderException((int)response.StatusCode, $"{Name} answered {(int)response.StatusCode}: {Shorten(body)}");
        }

        await using Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var reader = new StreamReader(stream);

        while (await reader.ReadLineAsync(cancellationToken) is string line)
        {
            if (!line.StartsWith("data:"))
            {
                continue;
            }

            string data = line["data:".Length..].Trim();
            if (data.Length == 0 || data == "[DONE]")
            {
                continue;
            }

            JsonNode? streamEvent = JsonNode.Parse(data);
            if (streamEvent?["error"] is JsonNode error)
            {
                throw new AiProviderException(502, $"{Name} stream error: {Shorten(error.ToJsonString())}");
            }

            string? text = streamEvent is null ? null : ReadText(streamEvent);
            if (!string.IsNullOrEmpty(text))
            {
                await onText(text);
            }
        }
    }

    /// <summary>A JSON body for HttpRequestMessage.</summary>
    protected static StringContent JsonBody(object body) =>
        new(JsonSerializer.Serialize(body), Encoding.UTF8, new MediaTypeHeaderValue("application/json"));

    private static string Shorten(string text) => text.Length <= 300 ? text : text[..300] + "…";
}
