using System.Text.Json.Nodes;
using Legatus.Server.Auth;

namespace Legatus.Server.State;

/// <summary>GET and PUT the signed-in user's app state.</summary>
public static class StateEndpoints
{
    public static void Map(WebApplication app)
    {
        var group = app.MapGroup("/api/state").RequireAuthorization();

        // 200 with the state, or 204 when this account has not saved anything yet.
        group.MapGet("/", async (HttpContext http, StateRepository states) =>
        {
            JsonObject? state = await states.LoadAsync(http.User.GetUserId());
            return state is null
                ? Results.NoContent()
                : Results.Content(state.ToJsonString(), "application/json");
        });

        group.MapPut("/", async (JsonObject state, HttpContext http, StateRepository states) =>
        {
            await states.SaveAsync(http.User.GetUserId(), state);
            return Results.NoContent();
        });
    }
}
