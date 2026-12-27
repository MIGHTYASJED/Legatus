using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Legatus.Server.Data;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;

namespace Legatus.Server.Ai;

public sealed record StoredProviderKey(
    int KeyId,
    string PlainKey,
    string Fingerprint,
    string MaskedPreview,
    DateTime? CreatedAt,
    bool IsFallback = false);

public sealed record ProviderKeySummary(int KeyId, string MaskedPreview, DateTime CreatedAt);

public sealed record ProviderKeyStatus(
    string Provider,
    bool Configured,
    bool ManagedInAdmin,
    int KeyCount,
    IReadOnlyList<ProviderKeySummary> Keys);

public sealed class ProviderKeyVault
{
    private static readonly string[] ProviderNames = ["Claude", "Gemini", "Groq", "OpenRouter"];

    private readonly Database _database;
    private readonly IDataProtector _protector;
    private readonly IOptionsMonitor<AiOptions> _options;
    private readonly ConcurrentDictionary<string, List<StoredProviderKey>> _keys =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly object _keysLock = new();

    public ProviderKeyVault(
        Database database,
        IDataProtectionProvider protectionProvider,
        IOptionsMonitor<AiOptions> options)
    {
        _database = database;
        _protector = protectionProvider.CreateProtector("Legatus.Admin.ProviderApiKeys.v1");
        _options = options;
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await using SqlConnection connection = await _database.OpenAsync(cancellationToken);
        await using var command = Database.Command(connection, null,
            "SELECT KeyId, ProviderName, ProtectedValue, KeyFingerprint, CreatedAt " +
            "FROM dbo.ProviderApiKeyEntries ORDER BY KeyId");
        await using SqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken);

        var loaded = new Dictionary<string, List<StoredProviderKey>>(StringComparer.OrdinalIgnoreCase);
        var repairedFingerprints = new List<(int KeyId, string Fingerprint)>();
        while (await reader.ReadAsync(cancellationToken))
        {
            string provider = NormalizeProvider(reader.GetString(1));
            string protectedValue = reader.GetString(2);
            string oldFingerprint = reader.GetString(3).Trim();
            DateTime createdAt = reader.GetDateTime(4);
            string plainKey;
            try
            {
                plainKey = _protector.Unprotect(protectedValue);
            }
            catch (CryptographicException)
            {
                continue;
            }

            string fingerprint = Fingerprint(plainKey);
            if (!fingerprint.Equals(oldFingerprint, StringComparison.OrdinalIgnoreCase))
            {
                repairedFingerprints.Add((reader.GetInt32(0), fingerprint));
            }

            if (!loaded.TryGetValue(provider, out List<StoredProviderKey>? providerKeys))
            {
                providerKeys = [];
                loaded[provider] = providerKeys;
            }
            providerKeys.Add(new StoredProviderKey(
                reader.GetInt32(0), plainKey, fingerprint, Mask(plainKey), createdAt));
        }
        await reader.DisposeAsync();

        foreach (var (keyId, fingerprint) in repairedFingerprints)
        {
            await using var repair = Database.Command(connection, null,
                "UPDATE dbo.ProviderApiKeyEntries SET KeyFingerprint = @Fingerprint WHERE KeyId = @KeyId",
                ("@Fingerprint", fingerprint), ("@KeyId", keyId));
            try
            {
                await repair.ExecuteNonQueryAsync(cancellationToken);
            }
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627)
            {
                // A migrated legacy key can match a key already added during an earlier startup.
                await using var duplicate = Database.Command(connection, null,
                    "DELETE FROM dbo.ProviderApiKeyEntries WHERE KeyId = @KeyId",
                    ("@KeyId", keyId));
                await duplicate.ExecuteNonQueryAsync(cancellationToken);
                if (loaded.TryGetValue(FindProvider(loaded, keyId), out List<StoredProviderKey>? providerKeys))
                {
                    providerKeys.RemoveAll(key => key.KeyId == keyId);
                }
            }
        }

        lock (_keysLock)
        {
            _keys.Clear();
            foreach ((string provider, List<StoredProviderKey> providerKeys) in loaded)
            {
                _keys[provider] = providerKeys.OrderBy(key => key.KeyId).ToList();
            }
        }
    }

    public IReadOnlyList<StoredProviderKey> GetAllApiKeys(string provider)
    {
        string normalized = NormalizeProvider(provider);
        List<StoredProviderKey> result;
        lock (_keysLock)
        {
            result = _keys.TryGetValue(normalized, out List<StoredProviderKey>? providerKeys)
                ? providerKeys.ToList()
                : [];
        }

        string fallback = GetOptions(_options.CurrentValue, normalized).ApiKey;
        if (!string.IsNullOrWhiteSpace(fallback))
        {
            string fingerprint = Fingerprint(fallback);
            if (!result.Any(key => key.Fingerprint.Equals(fingerprint, StringComparison.OrdinalIgnoreCase)))
            {
                result.Add(new StoredProviderKey(0, fallback, fingerprint, Mask(fallback), null, IsFallback: true));
            }
        }
        return result;
    }

    public string ResolveApiKey(string provider, string configuredFallback) =>
        GetAllApiKeys(provider).FirstOrDefault()?.PlainKey ?? configuredFallback;

    public IReadOnlyList<ProviderKeyStatus> GetStatuses()
    {
        AiOptions options = _options.CurrentValue;
        return ProviderNames.Select(name =>
        {
            List<StoredProviderKey> saved;
            lock (_keysLock)
            {
                saved = _keys.TryGetValue(name, out List<StoredProviderKey>? providerKeys)
                    ? providerKeys.ToList()
                    : [];
            }
            ProviderOptions provider = GetOptions(options, name);
            bool configured = (saved.Count > 0 || !string.IsNullOrWhiteSpace(provider.ApiKey))
                && !string.IsNullOrWhiteSpace(provider.Model);
            ProviderKeySummary[] summaries = saved
                .OrderBy(key => key.KeyId)
                .Select(key => new ProviderKeySummary(key.KeyId, key.MaskedPreview, key.CreatedAt!.Value))
                .ToArray();
            return new ProviderKeyStatus(name, configured, saved.Count > 0, summaries.Length, summaries);
        }).ToArray();
    }

    public async Task SetKeyAsync(
        string providerName, string rawKey, int adminUserId, CancellationToken cancellationToken = default)
    {
        string provider = NormalizeProvider(providerName);
        if (!IsValidSingleKey(rawKey))
        {
            throw new ArgumentException("Enter one trimmed API key without whitespace or commas.", nameof(rawKey));
        }
        if (rawKey.Length > 4096)
        {
            throw new ArgumentOutOfRangeException(nameof(rawKey), "API keys must be 4096 characters or fewer.");
        }

        string fingerprint = Fingerprint(rawKey);
        string protectedValue = _protector.Protect(rawKey);
        await using SqlConnection connection = await _database.OpenAsync(cancellationToken);
        await using SqlTransaction transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);
        await using var command = Database.Command(connection, transaction, """
            DECLARE @KeyId INT;
            SELECT @KeyId = KeyId
            FROM dbo.ProviderApiKeyEntries WITH (UPDLOCK, SERIALIZABLE)
            WHERE ProviderName = @ProviderName AND KeyFingerprint = @Fingerprint;

            IF @KeyId IS NULL
            BEGIN
                INSERT INTO dbo.ProviderApiKeyEntries
                    (ProviderName, ProtectedValue, KeyFingerprint, CreatedByUserId)
                VALUES (@ProviderName, @ProtectedValue, @Fingerprint, @ActorUserId);
                SET @KeyId = CONVERT(INT, SCOPE_IDENTITY());
            END;

            INSERT INTO dbo.AdminAuditLog (ActorUserId, Action, Details)
            VALUES (@ActorUserId, N'provider_key_added', CONCAT(@ProviderName, N' key added'));

            SELECT KeyId, CreatedAt
            FROM dbo.ProviderApiKeyEntries
            WHERE KeyId = @KeyId;
            """,
            ("@ProviderName", provider),
            ("@Fingerprint", fingerprint),
            ("@ProtectedValue", protectedValue),
            ("@ActorUserId", adminUserId));
        int keyId;
        DateTime createdAt;
        await using (SqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            await reader.ReadAsync(cancellationToken);
            keyId = reader.GetInt32(0);
            createdAt = reader.GetDateTime(1);
        }
        await transaction.CommitAsync(cancellationToken);

        lock (_keysLock)
        {
            List<StoredProviderKey> providerKeys = _keys.GetOrAdd(provider, _ => []);
            AppendKey(providerKeys, new StoredProviderKey(keyId, rawKey, fingerprint, Mask(rawKey), createdAt));
        }
    }

    public async Task<bool> DeleteKeyAsync(
        string providerName, int keyId, int adminUserId, CancellationToken cancellationToken = default)
    {
        string provider = NormalizeProvider(providerName);
        await using SqlConnection connection = await _database.OpenAsync(cancellationToken);
        await using SqlTransaction transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);
        await using var command = Database.Command(connection, transaction, """
            DELETE FROM dbo.ProviderApiKeyEntries
            WHERE ProviderName = @ProviderName AND KeyId = @KeyId;
            DECLARE @Deleted INT = @@ROWCOUNT;
            IF @Deleted > 0
                INSERT INTO dbo.AdminAuditLog (ActorUserId, Action, Details)
                VALUES (@ActorUserId, N'provider_key_removed', CONCAT(@ProviderName, N' key removed'));
            SELECT @Deleted;
            """,
            ("@ProviderName", provider), ("@KeyId", keyId), ("@ActorUserId", adminUserId));
        bool deleted = Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken)) > 0;
        await transaction.CommitAsync(cancellationToken);
        if (deleted)
        {
            lock (_keysLock)
            {
                if (_keys.TryGetValue(provider, out List<StoredProviderKey>? providerKeys))
                {
                    providerKeys.RemoveAll(key => key.KeyId == keyId);
                }
            }
        }
        return deleted;
    }

    public async Task DeleteAllKeysAsync(
        string providerName, int adminUserId, CancellationToken cancellationToken = default)
    {
        string provider = NormalizeProvider(providerName);
        await using SqlConnection connection = await _database.OpenAsync(cancellationToken);
        await using SqlTransaction transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);
        await using var command = Database.Command(connection, transaction, """
            DELETE FROM dbo.ProviderApiKeyEntries WHERE ProviderName = @ProviderName;
            INSERT INTO dbo.AdminAuditLog (ActorUserId, Action, Details)
            VALUES (@ActorUserId, N'provider_keys_cleared', CONCAT(@ProviderName, N' keys cleared'));
            """,
            ("@ProviderName", provider), ("@ActorUserId", adminUserId));
        await command.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        lock (_keysLock)
        {
            _keys.TryRemove(provider, out _);
        }
    }

    internal static bool IsValidSingleKey(string? rawKey) =>
        !string.IsNullOrEmpty(rawKey)
        && rawKey.Length <= 4096
        && rawKey == rawKey.Trim()
        && !rawKey.Contains(',')
        && !rawKey.Any(char.IsWhiteSpace);

    internal static bool AppendKey(List<StoredProviderKey> keys, StoredProviderKey key)
    {
        if (keys.Any(existing => existing.Fingerprint.Equals(key.Fingerprint, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }
        keys.Add(key);
        keys.Sort((left, right) => left.KeyId.CompareTo(right.KeyId));
        return true;
    }

    internal static string Fingerprint(string plainKey) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(plainKey)));

    private static string Mask(string plainKey) =>
        plainKey.Length <= 8 ? new string('*', plainKey.Length) : $"{plainKey[..4]}...{plainKey[^4..]}";

    private static string NormalizeProvider(string provider) =>
        ProviderNames.FirstOrDefault(name => name.Equals(provider, StringComparison.OrdinalIgnoreCase))
        ?? throw new ArgumentException("Choose Claude, Gemini, Groq or OpenRouter.", nameof(provider));

    private static string FindProvider(Dictionary<string, List<StoredProviderKey>> loaded, int keyId) =>
        loaded.FirstOrDefault(pair => pair.Value.Any(key => key.KeyId == keyId)).Key ?? "";

    private static ProviderOptions GetOptions(AiOptions options, string provider) =>
        provider switch
        {
            "Claude" => options.Claude,
            "Gemini" => options.Gemini,
            "Groq" => options.Groq,
            "OpenRouter" => options.OpenRouter,
            _ => throw new ArgumentOutOfRangeException(nameof(provider)),
        };
}
