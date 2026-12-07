using System.Diagnostics;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Legatus.Server.Data;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;

namespace Legatus.Server.Ai;

/// <summary>
/// Meaning search for memory ("vector recall").
/// Each memory text is turned into 768 numbers (an embedding) by Google's embedding model,
/// then cached in SQL Server. SQL Server 2025+ ranks native vectors; older supported
/// versions rank cached JSON vectors in the application. Uses the Gemini API key.
/// If anything fails, the caller falls back to keyword recall in the browser.
/// </summary>
public sealed class EmbeddingService
{
    public const int Dimensions = 768;            // must match the embedding model and database/05_vector_memory.sql
    private const int MaxTextLength = 2000;        // longer texts are cut; the start carries the meaning
    private const int BatchSize = 100;             // the most texts Google accepts in one request

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IOptionsMonitor<AiOptions> _options;
    private readonly ProviderKeyVault _keyVault;
    private readonly Database _database;
    private readonly ConcurrentDictionary<string, long> _nextKeyIndexes = new(StringComparer.OrdinalIgnoreCase);

    public EmbeddingService(
        IHttpClientFactory httpClientFactory,
        IOptionsMonitor<AiOptions> options,
        ProviderKeyVault keyVault,
        Database database)
    {
        _httpClientFactory = httpClientFactory;
        _options = options;
        _keyVault = keyVault;
        _database = database;
    }

    private string ModelName => _options.CurrentValue.EmbeddingModel;

    public bool IsConfigured =>
        _keyVault.GetAllApiKeys("Gemini").Count > 0 && !string.IsNullOrWhiteSpace(ModelName);

    public string Model => ModelName;

    /// <summary>
    /// For each named list, returns the positions of the k texts closest in meaning to the query,
    /// in their original order (oldest first), like the keyword version in app.js.
    /// </summary>
    public async Task<Dictionary<string, int[]>> RankAsync(
        string query, IReadOnlyDictionary<string, string[]> lists, int k, CancellationToken cancellationToken)
    {
        int sqlMajorVersion = await GetSqlMajorVersionAsync(cancellationToken);
        return sqlMajorVersion >= 17
            ? await RankWithNativeVectorsAsync(query, lists, k, cancellationToken)
            : await RankWithJsonVectorsAsync(query, lists, k, cancellationToken);
    }

    private async Task<int> GetSqlMajorVersionAsync(CancellationToken cancellationToken)
    {
        await using SqlConnection connection = await _database.OpenAsync(cancellationToken);
        await using var command = Database.Command(connection, null,
            "SELECT CAST(SERVERPROPERTY('ProductMajorVersion') AS int)");
        object? result = await command.ExecuteScalarAsync(cancellationToken);
        return result is null or DBNull
            ? throw new InvalidOperationException("SQL Server did not return its product major version.")
            : Convert.ToInt32(result);
    }

    private async Task<Dictionary<string, int[]>> RankWithNativeVectorsAsync(
        string query, IReadOnlyDictionary<string, string[]> lists, int k, CancellationToken cancellationToken)
    {
        // Every distinct text once, keyed by its hash.
        var hashOf = new Dictionary<string, string>();
        foreach (string text in lists.Values.SelectMany(list => list).Select(Clean).Where(text => text.Length > 0).Distinct())
        {
            hashOf[text] = Hash(text);
        }
        string hashesJson = JsonSerializer.Serialize(hashOf.Values);

        // 1. Which texts already have a vector? (The connection is closed again before calling Google.)
        var known = new HashSet<string>();
        await using (SqlConnection lookup = await _database.OpenAsync(cancellationToken))
        await using (var command = Database.Command(lookup, null,
            "SELECT CONVERT(CHAR(64), TextHash, 2) FROM dbo.MemoryEmbeddings " +
            "WHERE Model = @Model AND TextHash IN (SELECT CONVERT(BINARY(32), value, 2) FROM OPENJSON(@Hashes))",
            ("@Model", ModelName), ("@Hashes", hashesJson)))
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                known.Add(reader.GetString(0));
            }
        }

        // 2. Ask Google for the vectors we don't have yet, and for the question's vector.
        string[] missing = hashOf.Keys.Where(text => !known.Contains(hashOf[text])).ToArray();
        var newVectors = new List<(string Hash, float[] Vector)>();
        foreach (string[] batch in missing.Chunk(BatchSize))
        {
            float[][] vectors = await EmbedAsync(batch, "RETRIEVAL_DOCUMENT", cancellationToken);
            newVectors.AddRange(batch.Select((text, i) => (hashOf[text], vectors[i])));
        }
        float[] queryVector = (await EmbedAsync([Clean(query)], "RETRIEVAL_QUERY", cancellationToken))[0];

        // 3. Store the new vectors and let SQL Server measure the distance to every text.
        await using SqlConnection connection = await _database.OpenAsync(cancellationToken);
        foreach (var (hash, vector) in newVectors)
        {
            await SaveAsync(connection, hash, vector, cancellationToken);
        }

        var distance = new Dictionary<string, double>();
        await using (var command = Database.Command(connection, null,
            $"SELECT CONVERT(CHAR(64), TextHash, 2), VECTOR_DISTANCE('cosine', Embedding, CAST(@Query AS VECTOR({Dimensions}))) " +
            "FROM dbo.MemoryEmbeddings " +
            "WHERE Model = @Model AND TextHash IN (SELECT CONVERT(BINARY(32), value, 2) FROM OPENJSON(@Hashes))",
            ("@Query", JsonSerializer.Serialize(queryVector)), ("@Model", ModelName), ("@Hashes", hashesJson)))
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                distance[reader.GetString(0)] = reader.GetDouble(1);
            }
        }

        // 4. The k closest per list (smaller distance = closer meaning), back in their original order.
        return lists.ToDictionary(
            list => list.Key,
            list => list.Value
                .Select((text, index) => (index, distance:
                    hashOf.TryGetValue(Clean(text), out string? hash) ? distance.GetValueOrDefault(hash, double.MaxValue) : double.MaxValue))
                .OrderBy(item => item.distance)
                .Take(k)
                .Select(item => item.index)
                .Order()
                .ToArray());
    }

    private async Task<Dictionary<string, int[]>> RankWithJsonVectorsAsync(
        string query, IReadOnlyDictionary<string, string[]> lists, int k, CancellationToken cancellationToken)
    {
        var hashOf = new Dictionary<string, string>();
        foreach (string text in lists.Values.SelectMany(list => list).Select(Clean).Where(text => text.Length > 0).Distinct())
        {
            hashOf[text] = Hash(text);
        }
        string hashesJson = JsonSerializer.Serialize(hashOf.Values);

        var vectors = new Dictionary<string, float[]>(StringComparer.Ordinal);
        await using (SqlConnection lookup = await _database.OpenAsync(cancellationToken))
        await using (var command = Database.Command(lookup, null,
            "SELECT CONVERT(CHAR(64), TextHash, 2), EmbeddingJson FROM dbo.MemoryEmbeddingsJson " +
            "WHERE Model = @Model AND TextHash IN (SELECT CONVERT(BINARY(32), value, 2) FROM OPENJSON(@Hashes))",
            ("@Model", ModelName), ("@Hashes", hashesJson)))
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                vectors[reader.GetString(0)] = DeserializeVector(reader.GetString(1));
            }
        }

        string[] missing = hashOf.Keys.Where(text => !vectors.ContainsKey(hashOf[text])).ToArray();
        var newVectors = new List<(string Hash, float[] Vector)>();
        foreach (string[] batch in missing.Chunk(BatchSize))
        {
            float[][] embedded = await EmbedAsync(batch, "RETRIEVAL_DOCUMENT", cancellationToken);
            for (int i = 0; i < batch.Length; i++)
            {
                string hash = hashOf[batch[i]];
                vectors[hash] = embedded[i];
                newVectors.Add((hash, embedded[i]));
            }
        }

        float[] queryVector = (await EmbedAsync([Clean(query)], "RETRIEVAL_QUERY", cancellationToken))[0];
        if (newVectors.Count > 0)
        {
            await using SqlConnection connection = await _database.OpenAsync(cancellationToken);
            foreach (var (hash, vector) in newVectors)
            {
                await SaveJsonVectorAsync(connection, hash, vector, cancellationToken);
            }
        }

        return lists.ToDictionary(
            list => list.Key,
            list => list.Value
                .Select((text, index) => (index, distance:
                    hashOf.TryGetValue(Clean(text), out string? hash) && vectors.TryGetValue(hash, out float[]? vector)
                        ? CosineDistance(queryVector, vector)
                        : double.MaxValue))
                .OrderBy(item => item.distance)
                .Take(k)
                .Select(item => item.index)
                .Order()
                .ToArray());
    }

    /// <summary>Logs one embedding call in AiCalls, like every other AI call. Never throws.</summary>
    public async Task LogAsync(int userId, bool succeeded, Stopwatch timer, string? error)
    {
        try
        {
            await using SqlConnection connection = await _database.OpenAsync();
            await using var command = Database.Command(connection, null,
                "EXEC dbo.usp_LogAiCall @UserId, @Provider, @ModelName, @Tier, @Succeeded, @DurationMs, @ErrorText",
                ("@UserId", userId), ("@Provider", "Gemini"), ("@ModelName", ModelName), ("@Tier", "embed"),
                ("@Succeeded", succeeded), ("@DurationMs", (int)timer.ElapsedMilliseconds), ("@ErrorText", error));
            await command.ExecuteNonQueryAsync();
        }
        catch
        {
            // Logging must never break recall.
        }
    }

    /// <summary>Asks Google for one embedding per text. Docs: https://ai.google.dev/gemini-api/docs/embeddings</summary>
    private async Task<float[][]> EmbedAsync(string[] texts, string taskType, CancellationToken cancellationToken)
    {
        IReadOnlyList<StoredProviderKey> keys = _keyVault.GetAllApiKeys("Gemini");
        if (keys.Count == 0)
        {
            throw new AiProviderException(503, "Embeddings: no Gemini API key is configured.");
        }

        long firstKey = _nextKeyIndexes.AddOrUpdate("Gemini", 0, (_, current) => unchecked(current + 1));
        int start = (int)(((firstKey % keys.Count) + keys.Count) % keys.Count);
        AiProviderException? lastError = null;
        for (int offset = 0; offset < keys.Count; offset++)
        {
            try
            {
                return await EmbedWithKeyAsync(texts, taskType, keys[(start + offset) % keys.Count].PlainKey, cancellationToken);
            }
            catch (AiProviderException ex) when (!cancellationToken.IsCancellationRequested)
            {
                lastError = ex;
            }
        }
        throw lastError ?? new AiProviderException(503, "Embeddings: all Gemini API keys failed.");
    }

    private async Task<float[][]> EmbedWithKeyAsync(
        string[] texts, string taskType, string apiKey, CancellationToken cancellationToken)
    {
        string url = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(ModelName)}:batchEmbedContents";
        var body = new
        {
            requests = texts.Select(text => new
            {
                model = $"models/{ModelName}",
                content = new { parts = new[] { new { text } } },
                taskType,
                outputDimensionality = Dimensions,
            }),
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("x-goog-api-key", apiKey);

        HttpClient client = _httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(15);
        using HttpResponseMessage response = await client.SendAsync(request, cancellationToken);
        string json = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new AiProviderException((int)response.StatusCode,
                $"Embeddings answered {(int)response.StatusCode}: {(json.Length <= 300 ? json : json[..300])}");
        }

        JsonArray embeddings = JsonNode.Parse(json)?["embeddings"]?.AsArray()
            ?? throw new AiProviderException(502, "Embeddings: the answer had no embeddings.");
        float[][] vectors = embeddings
            .Select(e => e?["values"]?.AsArray().Select(v => v!.GetValue<float>()).ToArray() ?? [])
            .ToArray();
        if (vectors.Length != texts.Length || vectors.Any(v => v.Length != Dimensions))
        {
            throw new AiProviderException(502, $"Embeddings: expected {texts.Length} vectors of {Dimensions} numbers.");
        }
        return vectors;
    }

    private async Task SaveAsync(SqlConnection connection, string hash, float[] vector, CancellationToken cancellationToken)
    {
        await using var command = Database.Command(connection, null,
            "IF NOT EXISTS (SELECT 1 FROM dbo.MemoryEmbeddings WHERE Model = @Model AND TextHash = CONVERT(BINARY(32), @Hash, 2)) " +
            $"INSERT INTO dbo.MemoryEmbeddings (Model, TextHash, Embedding) VALUES (@Model, CONVERT(BINARY(32), @Hash, 2), CAST(@Vector AS VECTOR({Dimensions})))",
            ("@Model", ModelName), ("@Hash", hash), ("@Vector", JsonSerializer.Serialize(vector)));
        try
        {
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        catch (SqlException ex) when (ex.Number == 2627)
        {
            // Another request stored the same text at the same moment. That's fine.
        }
    }

    private async Task SaveJsonVectorAsync(
        SqlConnection connection, string hash, float[] vector, CancellationToken cancellationToken)
    {
        await using var command = Database.Command(connection, null,
            "IF NOT EXISTS (SELECT 1 FROM dbo.MemoryEmbeddingsJson WHERE Model = @Model AND TextHash = CONVERT(BINARY(32), @Hash, 2)) " +
            "INSERT INTO dbo.MemoryEmbeddingsJson (Model, TextHash, EmbeddingJson) " +
            "VALUES (@Model, CONVERT(BINARY(32), @Hash, 2), @EmbeddingJson)",
            ("@Model", ModelName),
            ("@Hash", hash),
            ("@EmbeddingJson", JsonSerializer.Serialize(vector)));
        try
        {
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        catch (SqlException ex) when (ex.Number == 2627)
        {
            // Another request stored the same text at the same moment. That's fine.
        }
    }

    private static float[] DeserializeVector(string json)
    {
        float[]? vector = JsonSerializer.Deserialize<float[]>(json);
        if (vector is null || vector.Length != Dimensions || vector.Any(value => !float.IsFinite(value)))
        {
            throw new InvalidDataException($"A cached memory vector must contain {Dimensions} finite numbers.");
        }
        return vector;
    }

    internal static double CosineDistance(float[] left, float[] right)
    {
        double dot = 0;
        double leftMagnitude = 0;
        double rightMagnitude = 0;
        for (int i = 0; i < Dimensions; i++)
        {
            dot += left[i] * right[i];
            leftMagnitude += left[i] * left[i];
            rightMagnitude += right[i] * right[i];
        }

        if (leftMagnitude == 0 || rightMagnitude == 0)
        {
            return 1;
        }

        double similarity = dot / Math.Sqrt(leftMagnitude * rightMagnitude);
        return 1 - Math.Clamp(similarity, -1, 1);
    }

    private static string Clean(string text)
    {
        string trimmed = text.Trim();
        return trimmed.Length <= MaxTextLength ? trimmed : trimmed[..MaxTextLength];
    }

    /// <summary>SHA-256 of the text as 64 hex characters (the same form SQL Server's CONVERT(..., 2) gives).</summary>
    private static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
}
