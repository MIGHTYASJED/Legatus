using System.Diagnostics;
using System.IO;
using System.Net.Http;
using Legatus.Server.Data;
using Microsoft.Extensions.Options;

namespace Legatus.Server.Ai;

/// <summary>
/// Sends a prompt to the first provider that works, in the order set by "Ai:Order" in appsettings.json.
/// A provider is skipped if it has no API key. A connection failure before any text arrives
/// is retried once after one minute before moving to the next provider. Every attempt is logged.
/// </summary>
public sealed class AiGateway
{
    private readonly IReadOnlyList<IAiProvider> _providers;
    private readonly Database _database;
    private readonly ILogger<AiGateway> _logger;

    public AiGateway(IEnumerable<IAiProvider> providers, IOptions<AiOptions> options, Database database, ILogger<AiGateway> logger)
    {
        List<string> order = options.Value.Order
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .ToList();
        int Rank(IAiProvider provider)
        {
            int index = order.FindIndex(name => name.Equals(provider.Name, StringComparison.OrdinalIgnoreCase));
            return index < 0 ? order.Count : index;
        }

        _providers = providers.OrderBy(Rank).ToList();   // OrderBy is stable, so unlisted ones keep their Program.cs order
        _database = database;
        _logger = logger;
    }

    public bool IsConfigured => _providers.Any(p => p.IsConfigured);

    /// <summary>Streams the reply into onText. Throws the last provider's error if every provider fails.</summary>
    public async Task StreamAsync(int userId, string prompt, string tier, Func<string, Task> onText, CancellationToken cancellationToken)
    {
        AiProviderException? lastError = null;

        foreach (IAiProvider provider in _providers.Where(p => p.IsConfigured))
        {
            for (int attempt = 0; ; attempt++)
            {
                bool started = false;
                var timer = Stopwatch.StartNew();
                try
                {
                    await provider.StreamAsync(prompt, tier, async text =>
                    {
                        started = true;
                        await onText(text);
                    }, cancellationToken);

                    await LogAsync(userId, provider, tier, true, timer, null);
                    return;
                }
                catch (Exception ex) when (!cancellationToken.IsCancellationRequested)   // the user pressing Stop is not a failure
                {
                    await LogAsync(userId, provider, tier, false, timer, ex.Message);
                    _logger.LogWarning("{Provider} failed: {Message}", provider.Name, ex.Message);

                    // Part of the reply was already sent to the browser, so another provider can't take over.
                    if (started)
                    {
                        return;
                    }

                    if (attempt == 0 && IsConnectionFailure(ex))
                    {
                        _logger.LogWarning("{Provider} connection failed; retrying in one minute.", provider.Name);
                        await Task.Delay(TimeSpan.FromMinutes(1), cancellationToken);
                        continue;
                    }

                    lastError = ex as AiProviderException ?? new AiProviderException(502, $"{provider.Name}: {ex.Message}");
                    break;
                }
            }
        }

        throw lastError ?? new AiProviderException(503, "No AI provider is configured. Add an API key in appsettings.json.");
    }

    private static bool IsConnectionFailure(Exception exception) =>
        exception is HttpRequestException or IOException or TaskCanceledException;

    private async Task LogAsync(int userId, IAiProvider provider, string tier, bool succeeded, Stopwatch timer, string? error)
    {
        try
        {
            await using var connection = await _database.OpenAsync();
            await using var command = Database.Command(connection, null,
                "EXEC dbo.usp_LogAiCall @UserId, @Provider, @ModelName, @Tier, @Succeeded, @DurationMs, @ErrorText",
                ("@UserId", userId), ("@Provider", provider.Name), ("@ModelName", provider.ModelFor(tier)),
                ("@Tier", tier), ("@Succeeded", succeeded), ("@DurationMs", (int)timer.ElapsedMilliseconds),
                ("@ErrorText", error));
            await command.ExecuteNonQueryAsync();
        }
        catch (Exception ex)
        {
            // Logging must never break a reply.
            _logger.LogWarning("Could not log the AI call: {Message}", ex.Message);
        }
    }
}
