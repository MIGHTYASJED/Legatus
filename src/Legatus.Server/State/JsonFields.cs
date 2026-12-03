using System.Text.Json.Nodes;

namespace Legatus.Server.State;

/// <summary>
/// Small helpers for moving values between the app's JSON and table columns.
/// "Take" reads a property AND removes it, so whatever is left over at the end
/// can be stored in the row's Extra column without losing anything.
/// </summary>
internal static class JsonFields
{
    public static JsonNode? Take(JsonObject obj, string key)
    {
        if (!obj.TryGetPropertyValue(key, out JsonNode? value))
        {
            return null;
        }
        obj.Remove(key);
        return value;
    }

    public static string? TakeString(JsonObject obj, string key) => AsString(Take(obj, key));

    public static int? TakeInt(JsonObject obj, string key) =>
        Take(obj, key) is JsonValue v && v.TryGetValue(out double d) ? (int)d : null;

    public static bool TakeBool(JsonObject obj, string key) =>
        Take(obj, key) is JsonValue v && v.TryGetValue(out bool b) && b;

    /// <summary>The app stores times as milliseconds since 1970 (JavaScript Date.now()).</summary>
    public static DateTime? TakeTime(JsonObject obj, string key) =>
        Take(obj, key) is JsonValue v && v.TryGetValue(out double ms) && Math.Abs(ms) < 8.6e15   // DateTime's range
            ? DateTime.UnixEpoch.AddMilliseconds(ms)
            : null;

    public static JsonArray TakeArray(JsonObject obj, string key) => Take(obj, key) as JsonArray ?? new JsonArray();

    public static JsonObject TakeObject(JsonObject obj, string key) => Take(obj, key) as JsonObject ?? new JsonObject();

    public static string? AsString(JsonNode? node) =>
        node is JsonValue v && v.TryGetValue(out string? text) ? text : node?.ToJsonString();

    /// <summary>
    /// What is left of an object after its columns were taken, as JSON for the Extra column.
    /// Keys starting with "_" are skipped: the app uses them for temporary on-screen state.
    /// </summary>
    public static string? Leftover(JsonObject obj)
    {
        RemoveTemporary(obj);
        return obj.Count == 0 ? null : obj.ToJsonString();
    }

    /// <summary>Removes the keys starting with "_" (the app's temporary on-screen state, e.g. "_live").</summary>
    public static void RemoveTemporary(JsonObject obj)
    {
        foreach (string key in obj.Select(p => p.Key).Where(k => k.StartsWith('_')).ToList())
        {
            obj.Remove(key);
        }
    }

    /// <summary>Starts a JSON object from an Extra column (or empty).</summary>
    public static JsonObject FromExtra(string? extra) =>
        extra is null ? new JsonObject() : JsonNode.Parse(extra) as JsonObject ?? new JsonObject();

    /// <summary>Sets a property only when there is a value, so missing columns stay missing.</summary>
    public static void Set(JsonObject obj, string key, JsonNode? value)
    {
        if (value is not null)
        {
            obj[key] = value;
        }
    }

    public static long ToMilliseconds(DateTime utc) =>
        (DateTime.SpecifyKind(utc, DateTimeKind.Utc) - DateTime.UnixEpoch).Ticks / TimeSpan.TicksPerMillisecond;
}
