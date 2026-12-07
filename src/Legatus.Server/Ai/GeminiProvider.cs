using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;

namespace Legatus.Server.Ai;

/// <summary>Google's Gemini API. Docs: https://ai.google.dev/api/generate-content</summary>
public sealed class GeminiProvider : AiProviderBase
{
    public GeminiProvider(
        IHttpClientFactory httpClientFactory, IOptionsMonitor<AiOptions> options, ProviderKeyVault keyVault)
        : base(httpClientFactory, options, keyVault)
    {
    }

    public override string Name => "Gemini";

    protected override HttpRequestMessage CreateRequest(string prompt, string model, string apiKey)
    {
        string url = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(model)}:streamGenerateContent?alt=sse";
        var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonBody(new
            {
                contents = new[] { new { role = "user", parts = new[] { new { text = prompt } } } },
                // Gemini 3 models always "think" a little, and thinking counts towards maxOutputTokens.
                // "low" is the smallest level every current Flash model accepts, so most of the limit is left for the reply.
                generationConfig = new { maxOutputTokens = MaxTokens, thinkingConfig = new { thinkingLevel = "low" } },
            }),
        };
        request.Headers.Add("x-goog-api-key", apiKey);
        return request;
    }

    // Text arrives in events like: {"candidates":[{"content":{"parts":[{"text":"Hi"}]}}]}
    protected override string? ReadText(JsonNode streamEvent)
    {
        JsonArray? parts = streamEvent["candidates"]?[0]?["content"]?["parts"]?.AsArray();
        return parts is null
            ? null
            : string.Concat(parts.Select(part => part?["text"]?.GetValue<string>() ?? ""));
    }
}
