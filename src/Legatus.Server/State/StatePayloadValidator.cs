using System.Text.Json.Nodes;

namespace Legatus.Server.State;

internal static class StatePayloadValidator
{
    public static string? Validate(JsonObject state)
    {
        bool isVersionThree = state["v"] is JsonValue version
            && version.TryGetValue(out int versionNumber)
            && versionNumber == 3;
        bool hasModerator = state["agents"] is JsonObject agents
            && agents["moderator"] is JsonObject moderator
            && moderator["mod"] is JsonValue isModeratorValue
            && isModeratorValue.TryGetValue(out bool isModerator)
            && isModerator;

        if (!isVersionThree
            || state["user"] is not JsonObject
            || !hasModerator
            || state["aboutYou"] is not JsonArray
            || state["defaultRoster"] is not JsonArray
            || state["projects"] is not JsonArray
            || state["chats"] is not JsonArray)
        {
            return "State must be a version 3 Legatus object with a user object, a Moderator agent, and aboutYou, defaultRoster, projects, and chats arrays.";
        }

        return null;
    }
}
