using System.Text.Json.Nodes;
using Legatus.Server.Auth;
using Legatus.Server.Data;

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

        group.MapPut("/", async (
            JsonObject state, HttpContext http, StateRepository states, PlanUsageService plans) =>
        {
            string? validationError = StatePayloadValidator.Validate(state);
            if (validationError is not null)
            {
                return ApiError.Create(StatusCodes.Status400BadRequest, "invalid_state", validationError);
            }

            string? planError = await plans.ValidateStateAsync(http.User.GetUserId(), state, http.RequestAborted);
            if (planError is not null)
            {
                return ApiError.Create(StatusCodes.Status403Forbidden, "plan_limit", planError);
            }

            await states.SaveAsync(http.User.GetUserId(), state);
            return Results.NoContent();
        });
    }
}
