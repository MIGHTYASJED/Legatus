using System.Diagnostics;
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
/// stored once in dbo.MemoryEmbeddings, and SQL Server ranks the texts by
/// VECTOR_DISTANCE('cosine', ...) to the user's question. Uses the Gemini API key.
/// If anything fails, the caller falls back to keyword recall in the browser.
/// </summary>
public sealed class EmbeddingService
{
    public const int Dimensions = 768;            // must match VECTOR(768) in database/05_vector_memory.sql
    private const int MaxTextLength = 2000;        // longer texts are cut; the start carries the meaning
    private const int BatchSize = 100;             // the most texts Google accepts in one request

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ProviderOptions _gemini;
    private readonly string _model;
    private readonly Database _database;

    public EmbeddingService(IHttpClientFactory httpClientFactory, IOptions<AiOptions> options, Database database)
    {
        _httpClientFactory = httpClientFactory;
        _gemini = options.Value.Gemini;
        _model = options.Value.EmbeddingModel;
        _database = database;
    }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_gemini.ApiKey) && !string.IsNullOrWhiteSpace(_model);

    public string Model => _model;

    /// <summary>
    /// For each named list, returns the positions of the k texts closest in meaning to the query,
    /// in their original order (oldest first), like the keyword version in app.js.
    /// </summary>
    public async Task<Dictionary<string, int[]>> RankAsync(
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
            ("@Model", _model), ("@Hashes", hashesJson)))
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
            ("@Query", JsonSerializer.Serialize(queryVector)), ("@Model", _model), ("@Hashes", hashesJson)))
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

    /// <summary>Logs one embedding call in AiCalls, like every other AI call. Never throws.</summary>
    public async Task LogAsync(int userId, bool succeeded, Stopwatch timer, string? error)
    {
        try
        {
            await using SqlConnection connection = await _database.OpenAsync();
            await using var command = Database.Command(connection, null,
                "EXEC dbo.usp_LogAiCall @UserId, @Provider, @ModelName, @Tier, @Succeeded, @DurationMs, @ErrorText",
                ("@UserId", userId), ("@Provider", "Gemini"), ("@ModelName", _model), ("@Tier", "embed"),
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
        string url = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(_model)}:batchEmbedContents";
        var body = new
        {
            requests = texts.Select(text => new
            {
                model = $"models/{_model}",
                content = new { parts = new[] { new { text } } },
                taskType,
                outputDimensionality = Dimensions,
            }),
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("x-goog-api-key", _gemini.ApiKey);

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
            ("@Model", _model), ("@Hash", hash), ("@Vector", JsonSerializer.Serialize(vector)));
        try
        {
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        catch (SqlException ex) when (ex.Number == 2627)
        {
            // Another request stored the same text at the same moment. That's fine.
        }
    }

    private static string Clean(string text)
    {
        string trimmed = text.Trim();
        return trimmed.Length <= MaxTextLength ? trimmed : trimmed[..MaxTextLength];
    }

    /// <summary>SHA-256 of the text as 64 hex characters (the same form SQL Server's CONVERT(..., 2) gives).</summary>
    private static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
}
