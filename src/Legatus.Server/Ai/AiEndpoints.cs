using System.Diagnostics;
using Legatus.Server.Auth;
using Legatus.Server.Data;

namespace Legatus.Server.Ai;

public sealed record CompleteRequest(string? Prompt, string? Tier);

public sealed record MemoryRankRequest(string? Query, Dictionary<string, string[]>? Lists, int K);

/// <summary>The endpoints the browser calls for agent replies, memory recall and the microphone.</summary>
public static class AiEndpoints
{
    public static void Map(WebApplication app)
    {
        // Tells the page which features have API keys, so it can fall back to demo replies.
        app.MapGet("/api/ai/status", (AiGateway gateway, Transcriber transcriber, EmbeddingService embeddings) =>
            Results.Json(new { chat = gateway.IsConfigured, transcribe = transcriber.IsConfigured, memory = embeddings.IsConfigured }));

        app.MapPost("/api/ai/complete", CompleteAsync).RequireAuthorization().RequireRateLimiting("ai");
        app.MapPost("/api/memory/rank", RankMemoryAsync).RequireAuthorization().RequireRateLimiting("recall");
        // This form endpoint relies on the SameSite cookie instead of an antiforgery token.
        app.MapPost("/api/ai/transcribe", TranscribeAsync).RequireAuthorization().RequireRateLimiting("ai").DisableAntiforgery();
    }

    /// <summary>
    /// Streams the reply back as plain text, piece by piece, so the agent appears to type.
    /// If no provider can answer, returns a JSON error instead: { code, message }.
    /// </summary>
    private static async Task CompleteAsync(
        CompleteRequest request, HttpContext http, AiGateway gateway, PlanUsageService plans)
    {
        string tier = request.Tier == "quick" ? "quick" : "default";
        bool started = false;

        if (!gateway.IsConfigured)
        {
            await ApiError.Create(
                StatusCodes.Status503ServiceUnavailable, "not_configured",
                "No AI provider is configured. An administrator can add a provider key.")
                .ExecuteAsync(http);
            return;
        }

        if (!await plans.TryConsumeAiRequestAsync(http.User.GetUserId(), http.RequestAborted))
        {
            PlanUsage usage = await plans.GetUsageAsync(http.User.GetUserId(), http.RequestAborted);
            await ApiError.Create(
                StatusCodes.Status429TooManyRequests, "plan_limit",
                usage.DailyLimit == 0
                    ? "The daily AI reply limit was reached."
                    : $"You've reached today's {usage.Plan} plan limit ({usage.DailyLimit} AI replies). It resets at midnight UTC.")
                .ExecuteAsync(http);
            return;
        }

        try
        {
            await gateway.StreamAsync(http.User.GetUserId(), request.Prompt ?? "", tier, async text =>
            {
                if (!started)
                {
                    started = true;
                    http.Response.ContentType = "text/plain; charset=utf-8";
                    http.Response.Headers.CacheControl = "no-cache";
                }
                await http.Response.WriteAsync(text, http.RequestAborted);
                await http.Response.Body.FlushAsync(http.RequestAborted);
            }, http.RequestAborted);
        }
        catch (AiProviderException ex) when (!started)
        {
            // The page shows "Too many requests" for rate_limited, and the message for anything else.
            IResult error = ex.StatusCode switch
            {
                StatusCodes.Status429TooManyRequests => ApiError.Create(StatusCodes.Status429TooManyRequests, "rate_limited", ex.Message),
                StatusCodes.Status503ServiceUnavailable => ApiError.Create(StatusCodes.Status503ServiceUnavailable, "not_configured", ex.Message),
                _ => ApiError.Create(StatusCodes.Status502BadGateway, "ai_error", ex.Message),
            };
            await error.ExecuteAsync(http);
        }
    }

    /// <summary>
    /// Vector recall: for each list of memory texts, returns the positions of the k texts closest
    /// in meaning to the query. Any failure returns an error, and the page then uses keyword recall.
    /// </summary>
    private static async Task<IResult> RankMemoryAsync(
        MemoryRankRequest request, HttpContext http, EmbeddingService embeddings, ILogger<EmbeddingService> logger)
    {
        if (!embeddings.IsConfigured)
        {
            return ApiError.Create(StatusCodes.Status503ServiceUnavailable, "not_configured", "Vector recall needs a Gemini API key.");
        }

        Dictionary<string, string[]> lists = request.Lists ?? [];
        if (string.IsNullOrWhiteSpace(request.Query) || request.K is < 1 or > 10
            || lists.Count > 5 || lists.Values.Any(list => list is null) || lists.Values.Sum(list => list.Length) > 500)
        {
            return ApiError.Create(StatusCodes.Status400BadRequest, "invalid", "Send a query, 1 to 5 lists (500 texts in all) and k from 1 to 10.");
        }

        var timer = Stopwatch.StartNew();
        try
        {
            Dictionary<string, int[]> ranked = await embeddings.RankAsync(request.Query, lists, request.K, http.RequestAborted);
            await embeddings.LogAsync(http.User.GetUserId(), true, timer, null);
            return Results.Json(new { lists = ranked });
        }
        catch (Exception ex) when (!http.RequestAborted.IsCancellationRequested)
        {
            // Google down, no vector table (SQL Server older than 2025), timeout...: keyword recall takes over.
            logger.LogWarning("Vector recall failed, the page will use keyword recall: {Message}", ex.Message);
            await embeddings.LogAsync(http.User.GetUserId(), false, timer, ex.Message);
            return ApiError.Create(StatusCodes.Status503ServiceUnavailable, "unavailable", "Vector recall is unavailable right now.");
        }
    }

    private static async Task<IResult> TranscribeAsync(IFormFile audio, Transcriber transcriber, CancellationToken cancellationToken)
    {
        if (!transcriber.IsConfigured)
        {
            return ApiError.Create(StatusCodes.Status503ServiceUnavailable, "not_configured", "Add a Groq API key to use the microphone.");
        }

        try
        {
            string text = await transcriber.TranscribeAsync(audio, cancellationToken);
            return Results.Json(new { text });
        }
        catch (AiProviderException ex)
        {
            return ApiError.Create(StatusCodes.Status502BadGateway, "ai_error", ex.Message);
        }
    }
}
