using System.Diagnostics;
using System.Collections.Concurrent;
using Legatus.Server.Data;
using Microsoft.Extensions.Options;

namespace Legatus.Server.Ai;

/// <summary>
/// Sends a prompt to the first provider that works, in the order set by "Ai:Order" in appsettings.json.
/// A provider is skipped if it has no API key. If it fails before any text arrives,
/// the next one is tried. Every attempt is logged to the AiCalls table.
/// </summary>
public sealed class AiGateway
{
    private readonly IReadOnlyList<IAiProvider> _providers;
    private readonly Database _database;
    private readonly ProviderKeyVault _keyVault;
    private readonly ILogger<AiGateway> _logger;
    private readonly ConcurrentDictionary<string, long> _nextKeyIndexes = new(StringComparer.OrdinalIgnoreCase);

    public AiGateway(
        IEnumerable<IAiProvider> providers,
        IOptions<AiOptions> options,
        Database database,
        ProviderKeyVault keyVault,
        ILogger<AiGateway> logger)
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
        _keyVault = keyVault;
        _logger = logger;
    }

    public bool IsConfigured => _providers.Any(p => p.IsConfigured);

    /// <summary>Streams the reply into onText. Throws the last provider's error if every provider fails.</summary>
    public async Task StreamAsync(int userId, string prompt, string tier, Func<string, Task> onText, CancellationToken cancellationToken)
    {
        AiProviderException? lastError = null;

        foreach (IAiProvider provider in _providers.Where(p => p.IsConfigured))
        {
            IReadOnlyList<StoredProviderKey> keys = _keyVault.GetAllApiKeys(provider.Name);
            if (keys.Count == 0)
            {
                continue;
            }

            long firstKey = _nextKeyIndexes.AddOrUpdate(
                provider.Name, 0, (_, current) => unchecked(current + 1));
            int start = (int)(((firstKey % keys.Count) + keys.Count) % keys.Count);
            bool succeeded = await TryKeysAsync(keys, start, async key =>
            {
                bool started = false;
                var timer = Stopwatch.StartNew();
                try
                {
                    await provider.StreamAsync(prompt, tier, async text =>
                    {
                        started = true;
                        await onText(text);
                    }, cancellationToken, key.PlainKey);

                    await LogAsync(userId, provider, tier, true, timer, null);
                    return true;
                }
                catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
                {
                    await LogAsync(userId, provider, tier, false, timer, ex.Message);
                    _logger.LogWarning("{Provider} key attempt failed: {Message}", provider.Name, ex.Message);

                    // Part of the reply was already sent, so a different key/provider can't take over.
                    if (started)
                    {
                        return true;
                    }
                    lastError = ex as AiProviderException ?? new AiProviderException(502, $"{provider.Name}: {ex.Message}");
                    return false;
                }
            });
            if (succeeded)
            {
                return;
            }
        }

        throw lastError ?? new AiProviderException(503, "No AI provider is configured. Add an API key in appsettings.json.");
    }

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

    internal static async Task<bool> TryKeysAsync<T>(
        IReadOnlyList<T> keys, int startIndex, Func<T, Task<bool>> tryKey)
    {
        if (keys.Count == 0)
        {
            return false;
        }
        int first = ((startIndex % keys.Count) + keys.Count) % keys.Count;
        for (int offset = 0; offset < keys.Count; offset++)
        {
            if (await tryKey(keys[(first + offset) % keys.Count]))
            {
                return true;
            }
        }
        return false;
    }
}
