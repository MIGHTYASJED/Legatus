using System.Net.Http.Headers;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;

namespace Legatus.Server.Ai;

/// <summary>Groq's OpenAI-compatible chat API. Docs: https://console.groq.com/docs/api-reference</summary>
public sealed class GroqProvider : AiProviderBase
{
    public GroqProvider(
        IHttpClientFactory httpClientFactory, IOptionsMonitor<AiOptions> options, ProviderKeyVault keyVault)
        : base(httpClientFactory, options, keyVault)
    {
    }

    public override string Name => "Groq";

    protected override HttpRequestMessage CreateRequest(string prompt, string model, string apiKey)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "https://api.groq.com/openai/v1/chat/completions")
        {
            Content = JsonBody(new
            {
                model,
                max_tokens = MaxTokens,
                stream = true,
                messages = new[] { new { role = "user", content = prompt } },
            }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        return request;
    }

    // Text arrives in events like: {"choices":[{"delta":{"content":"Hi"}}]}
    protected override string? ReadText(JsonNode streamEvent) =>
        streamEvent["choices"]?[0]?["delta"]?["content"]?.GetValue<string>();
}
