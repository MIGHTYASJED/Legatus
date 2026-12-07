using System.Net.Http.Headers;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;

namespace Legatus.Server.Ai;

/// <summary>
/// OpenRouter: one key for hundreds of models from many companies, with an OpenAI-compatible API.
/// The model "openrouter/free" picks a free model that is available right now.
/// Docs: https://openrouter.ai/docs/api-reference/overview
/// </summary>
public sealed class OpenRouterProvider : AiProviderBase
{
    public OpenRouterProvider(
        IHttpClientFactory httpClientFactory, IOptionsMonitor<AiOptions> options, ProviderKeyVault keyVault)
        : base(httpClientFactory, options, keyVault)
    {
    }

    public override string Name => "OpenRouter";

    protected override HttpRequestMessage CreateRequest(string prompt, string model, string apiKey)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "https://openrouter.ai/api/v1/chat/completions")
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
        request.Headers.Add("X-Title", "Legatus");   // the app name shown in the OpenRouter dashboard
        return request;
    }

    // Same event shape as Groq: {"choices":[{"delta":{"content":"Hi"}}]}
    protected override string? ReadText(JsonNode streamEvent) =>
        streamEvent["choices"]?[0]?["delta"]?["content"]?.GetValue<string>();
}
