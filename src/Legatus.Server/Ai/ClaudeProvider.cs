using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;

namespace Legatus.Server.Ai;

/// <summary>Anthropic's Messages API. Docs: https://docs.claude.com/en/api/messages</summary>
public sealed class ClaudeProvider : AiProviderBase
{
    public ClaudeProvider(
        IHttpClientFactory httpClientFactory, IOptionsMonitor<AiOptions> options, ProviderKeyVault keyVault)
        : base(httpClientFactory, options, keyVault)
    {
    }

    public override string Name => "Claude";

    protected override HttpRequestMessage CreateRequest(string prompt, string model, string apiKey)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "https://api.anthropic.com/v1/messages")
        {
            Content = JsonBody(new
            {
                model,
                max_tokens = MaxTokens,
                stream = true,
                messages = new[] { new { role = "user", content = prompt } },
            }),
        };
        request.Headers.Add("x-api-key", apiKey);
        request.Headers.Add("anthropic-version", "2023-06-01");
        return request;
    }

    // Text arrives in events like: {"type":"content_block_delta","delta":{"type":"text_delta","text":"Hi"}}
    protected override string? ReadText(JsonNode streamEvent) =>
        streamEvent["type"]?.GetValue<string>() == "content_block_delta"
            ? streamEvent["delta"]?["text"]?.GetValue<string>()
            : null;
}
