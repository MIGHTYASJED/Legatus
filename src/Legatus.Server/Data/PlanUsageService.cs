using System.Text.Json.Nodes;
using Legatus.Server.State;
using Microsoft.Data.SqlClient;

namespace Legatus.Server.Data;

public sealed record PlanDefinition(string Name, int DailyAiLimit, int MaxCouncilAgents, int MaxDebateRounds);

public sealed record PlanUsage(
    string Plan,
    int DailyLimit,
    int UsedToday,
    int? RemainingToday,
    int MaxCouncilAgents,
    int MaxDebateRounds);

public sealed class PlanUsageService
{
    private static readonly IReadOnlyDictionary<string, PlanDefinition> Plans =
        new Dictionary<string, PlanDefinition>(StringComparer.OrdinalIgnoreCase)
        {
            ["Free"] = new("Free", 25, 3, 2),
            ["Pro"] = new("Pro", 1000, int.MaxValue, 5),
            ["Ultra"] = new("Ultra", 0, int.MaxValue, 5),
        };

    private readonly Database _database;
    private readonly StateRepository _states;

    public PlanUsageService(Database database, StateRepository states)
    {
        _database = database;
        _states = states;
    }

    public static IReadOnlyCollection<PlanDefinition> AllPlans => Plans.Values.ToArray();

    public static PlanDefinition GetDefinition(string? plan)
    {
        if (plan is not null && Plans.TryGetValue(plan, out PlanDefinition? definition))
        {
            return definition;
        }

        throw new InvalidOperationException($"The database contains an unsupported plan name: '{plan}'.");
    }

    public async Task<PlanUsage> GetUsageAsync(int userId, CancellationToken cancellationToken = default)
    {
        await using SqlConnection connection = await _database.OpenAsync(cancellationToken);
        await using var command = Database.Command(connection, null, """
            SELECT u.PlanName,
                   COALESCE((SELECT d.RequestCount FROM dbo.UserDailyUsage AS d
                             WHERE d.UserId = u.UserId
                               AND d.UsageDate = CONVERT(DATE, SYSUTCDATETIME())), 0) AS UsedToday
            FROM dbo.Users AS u
            WHERE u.UserId = @UserId AND u.IsSuspended = 0
            """, ("@UserId", userId));

        await using SqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            throw new InvalidOperationException("The signed-in account is unavailable.");
        }

        PlanDefinition plan = GetDefinition(reader.GetString(0));
        int used = reader.GetInt32(1);
        return ToUsage(plan, used);
    }

    public async Task<bool> TryConsumeAiRequestAsync(int userId, CancellationToken cancellationToken = default)
    {
        PlanUsage usage = await GetUsageAsync(userId, cancellationToken);
        await using SqlConnection connection = await _database.OpenAsync(cancellationToken);
        await using var command = Database.Command(connection, null,
            "EXEC dbo.usp_TryConsumeDailyUsage @UserId, @DailyLimit",
            ("@UserId", userId), ("@DailyLimit", usage.DailyLimit));
        object? result = await command.ExecuteScalarAsync(cancellationToken);
        return result is bool allowed && allowed;
    }

    public async Task<string?> ValidateStateAsync(int userId, JsonObject proposed, CancellationToken cancellationToken = default)
    {
        PlanUsage usage = await GetUsageAsync(userId, cancellationToken);
        JsonObject? existing = await _states.LoadAsync(userId);
        JsonObject? agents = proposed["agents"] as JsonObject;

        if (usage.MaxCouncilAgents != int.MaxValue
            && (!RosterAllowed(
                    proposed["defaultRoster"] as JsonArray,
                    existing?["defaultRoster"] as JsonArray,
                    agents,
                    existing?["agents"] as JsonObject,
                    usage.MaxCouncilAgents)
                || !RostersAllowed(
                    proposed["projects"] as JsonArray,
                    existing?["projects"] as JsonArray,
                    "roster",
                    agents,
                    existing?["agents"] as JsonObject,
                    usage.MaxCouncilAgents)
                || !RostersAllowed(
                    proposed["chats"] as JsonArray,
                    existing?["chats"] as JsonArray,
                    "agents",
                    agents,
                    existing?["agents"] as JsonObject,
                    usage.MaxCouncilAgents)))
        {
            return $"The {usage.Plan} plan allows up to {usage.MaxCouncilAgents} council agents plus the Moderator.";
        }

        if (!DebateRoundsAllowed(
                proposed["chats"] as JsonArray,
                existing?["chats"] as JsonArray,
                usage.MaxDebateRounds))
        {
            return $"The {usage.Plan} plan allows up to {usage.MaxDebateRounds} debate rounds.";
        }

        return null;
    }

    private static PlanUsage ToUsage(PlanDefinition plan, int used)
    {
        int? remaining = plan.DailyAiLimit == 0 ? null : Math.Max(0, plan.DailyAiLimit - used);
        return new PlanUsage(
            plan.Name,
            plan.DailyAiLimit,
            used,
            remaining,
            plan.MaxCouncilAgents,
            plan.MaxDebateRounds);
    }

    private static bool RosterAllowed(
        JsonArray? proposed,
        JsonArray? existing,
        JsonObject? proposedAgents,
        JsonObject? existingAgents,
        int limit)
    {
        if (proposed is null)
        {
            return true;
        }

        int count = CountCouncilAgents(proposed, proposedAgents);
        return count <= limit || SameRoster(proposed, existing, proposedAgents, existingAgents);
    }

    private static bool RostersAllowed(
        JsonArray? proposedItems,
        JsonArray? existingItems,
        string rosterProperty,
        JsonObject? proposedAgents,
        JsonObject? existingAgents,
        int limit)
    {
        if (proposedItems is null)
        {
            return true;
        }

        foreach (JsonObject item in proposedItems.OfType<JsonObject>())
        {
            JsonArray? roster = item[rosterProperty] as JsonArray;
            if (roster is null || CountCouncilAgents(roster, proposedAgents) <= limit)
            {
                continue;
            }

            string? id = ReadString(item["id"]);
            JsonObject? previous = existingItems?
                .OfType<JsonObject>()
                .FirstOrDefault(candidate => string.Equals(ReadString(candidate["id"]), id, StringComparison.Ordinal));
            if (previous is null || !SameRoster(roster, previous[rosterProperty] as JsonArray, proposedAgents, existingAgents))
            {
                return false;
            }
        }

        return true;
    }

    private static bool DebateRoundsAllowed(JsonArray? proposedChats, JsonArray? existingChats, int limit)
    {
        if (proposedChats is null)
        {
            return true;
        }

        foreach (JsonObject chat in proposedChats.OfType<JsonObject>())
        {
            int rounds = ReadInt(chat["rounds"]);
            if (rounds <= limit)
            {
                continue;
            }

            string? id = ReadString(chat["id"]);
            JsonObject? previous = existingChats?
                .OfType<JsonObject>()
                .FirstOrDefault(candidate => string.Equals(ReadString(candidate["id"]), id, StringComparison.Ordinal));
            if (previous is null || ReadInt(previous["rounds"]) < rounds)
            {
                return false;
            }
        }

        return true;
    }

    private static bool SameRoster(
        JsonArray? first,
        JsonArray? second,
        JsonObject? firstAgents,
        JsonObject? secondAgents)
    {
        if (first is null || second is null)
        {
            return first is null && second is null;
        }

        return CouncilAgentIds(first, firstAgents).SequenceEqual(CouncilAgentIds(second, secondAgents), StringComparer.Ordinal);
    }

    private static IEnumerable<string> CouncilAgentIds(JsonArray roster, JsonObject? agents) =>
        roster
            .Select(ReadString)
            .Where(id => id is not null && !IsModerator(id, agents))
            .Select(id => id!);

    private static int CountCouncilAgents(JsonArray roster, JsonObject? agents) =>
        CouncilAgentIds(roster, agents).Distinct(StringComparer.Ordinal).Count();

    private static bool IsModerator(string id, JsonObject? agents)
    {
        if (string.Equals(id, "moderator", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return agents?[id] is JsonObject agent
            && agent["mod"] is JsonValue value
            && value.TryGetValue(out bool isModerator)
            && isModerator;
    }

    private static string? ReadString(JsonNode? value) =>
        value is JsonValue json && json.TryGetValue(out string? result) ? result : null;

    private static int ReadInt(JsonNode? value) =>
        value is JsonValue json && json.TryGetValue(out int result) ? result : 0;
}
