using Legatus.Server.Ai;
using Legatus.Server.Auth;
using Legatus.Server.Data;

namespace Legatus.Server;

public sealed record SetPlanRequest(string? Plan);
public sealed record SetSuspensionRequest(bool Suspended);
public sealed record ReviewLoginLockoutRequest(bool Approved);
public sealed record SetProviderKeyRequest(string? ApiKey);

public static class AdminEndpoints
{
    private static readonly string[] ProviderNames = ["Claude", "Gemini", "Groq", "OpenRouter"];

    public static void Map(WebApplication app)
    {
        var group = app.MapGroup("/api/admin")
            .RequireAuthorization()
            .RequireRateLimiting("admin");

        group.MapGet("/summary", async (HttpContext http, IConfiguration configuration, AdminRepository admin) =>
        {
            if (!AdminAccess.IsAdmin(http.User, configuration))
            {
                return Results.Forbid();
            }

            return Results.Json(await admin.GetSummaryAsync(http.RequestAborted));
        });

        group.MapGet("/users", async (
            string? q, HttpContext http, IConfiguration configuration, AdminRepository admin) =>
        {
            if (!AdminAccess.IsAdmin(http.User, configuration))
            {
                return Results.Forbid();
            }
            if (q is { Length: > 100 })
            {
                return ApiError.Create(StatusCodes.Status400BadRequest, "invalid_search", "Search text must be 100 characters or fewer.");
            }

            return Results.Json(await admin.FindUsersAsync((q ?? "").Trim(), cancellationToken: http.RequestAborted));
        });

        group.MapGet("/blocked-users", async (
            HttpContext http, IConfiguration configuration, AdminRepository admin) =>
        {
            if (!AdminAccess.IsAdmin(http.User, configuration))
            {
                return Results.Forbid();
            }

            return Results.Json(await admin.GetBlockedUsersAsync(http.RequestAborted));
        });

        group.MapPut("/blocked-users/{userId:int}", async (
            int userId, ReviewLoginLockoutRequest request, HttpContext http,
            IConfiguration configuration, AdminRepository admin) =>
        {
            if (!AdminAccess.IsAdmin(http.User, configuration))
            {
                return Results.Forbid();
            }
            if (userId < 1)
            {
                return ApiError.Create(StatusCodes.Status400BadRequest, "invalid_user", "Choose a valid user.");
            }

            bool reviewed = await admin.ReviewLoginLockoutAsync(
                http.User.GetUserId(), userId, request.Approved, http.RequestAborted);
            return reviewed ? Results.NoContent() : Results.NotFound();
        });

        group.MapPut("/users/{userId:int}/plan", async (
            int userId, SetPlanRequest request, HttpContext http,
            IConfiguration configuration, AdminRepository admin) =>
        {
            if (!AdminAccess.IsAdmin(http.User, configuration))
            {
                return Results.Forbid();
            }
            if (userId < 1 || request.Plan is null || !PlanUsageService.AllPlans.Any(
                    plan => plan.Name.Equals(request.Plan, StringComparison.OrdinalIgnoreCase)))
            {
                return ApiError.Create(StatusCodes.Status400BadRequest, "invalid_plan", "Choose Free, Pro or Ultra.");
            }

            bool updated = await admin.SetPlanAsync(
                http.User.GetUserId(), userId, request.Plan, http.RequestAborted);
            return updated ? Results.NoContent() : Results.NotFound();
        });

        group.MapPut("/users/{userId:int}/suspension", async (
            int userId, SetSuspensionRequest request, HttpContext http,
            IConfiguration configuration, AdminRepository admin) =>
        {
            if (!AdminAccess.IsAdmin(http.User, configuration))
            {
                return Results.Forbid();
            }
            if (userId < 1)
            {
                return ApiError.Create(StatusCodes.Status400BadRequest, "invalid_user", "Choose a valid user.");
            }
            if (userId == http.User.GetUserId() && request.Suspended)
            {
                return ApiError.Create(StatusCodes.Status400BadRequest, "cannot_suspend_self", "You cannot suspend your own admin account.");
            }

            bool updated = await admin.SetSuspendedAsync(
                http.User.GetUserId(), userId, request.Suspended, http.RequestAborted);
            return updated ? Results.NoContent() : Results.NotFound();
        });

        group.MapGet("/usage", async (
            int? days, HttpContext http, IConfiguration configuration, AdminRepository admin) =>
        {
            if (!AdminAccess.IsAdmin(http.User, configuration))
            {
                return Results.Forbid();
            }
            int period = days ?? 7;
            if (period is < 1 or > 90)
            {
                return ApiError.Create(StatusCodes.Status400BadRequest, "invalid_period", "Choose a period from 1 to 90 days.");
            }

            return Results.Json(await admin.GetUsageAsync(period, cancellationToken: http.RequestAborted));
        });

        group.MapGet("/audit", async (
            HttpContext http, IConfiguration configuration, AdminRepository admin) =>
        {
            if (!AdminAccess.IsAdmin(http.User, configuration))
            {
                return Results.Forbid();
            }

            return Results.Json(await admin.GetAuditAsync(cancellationToken: http.RequestAborted));
        });

        group.MapGet("/billing/requests", async (
            HttpContext http, IConfiguration configuration, BillingRepository billing) =>
        {
            if (!AdminAccess.IsAdmin(http.User, configuration))
            {
                return Results.Forbid();
            }

            return Results.Json(await billing.GetPendingRequestsAsync(http.RequestAborted));
        });

        group.MapGet("/billing/requests/{requestId:long}/evidence", async (
            long requestId, HttpContext http, IConfiguration configuration, BillingRepository billing) =>
        {
            if (!AdminAccess.IsAdmin(http.User, configuration))
            {
                return Results.Forbid();
            }
            if (requestId < 1)
            {
                return ApiError.Create(StatusCodes.Status400BadRequest, "invalid_request", "Choose a valid payment request.");
            }

            BillingEvidence? evidence = await billing.GetEvidenceAsync(requestId, http.RequestAborted);
            return evidence is null
                ? Results.NotFound()
                : Results.File(evidence.Content, evidence.ContentType);
        });

        group.MapPut("/billing/requests/{requestId:long}", async (
            long requestId, ReviewBillingRequest request, HttpContext http,
            IConfiguration configuration, BillingRepository billing) =>
        {
            if (!AdminAccess.IsAdmin(http.User, configuration))
            {
                return Results.Forbid();
            }
            if (requestId < 1 || request.Approved is null || request.Note is { Length: > 300 })
            {
                return ApiError.Create(StatusCodes.Status400BadRequest, "invalid_review", "Choose approve or reject and a note of 300 characters or fewer.");
            }

            bool reviewed = await billing.ReviewRequestAsync(
                http.User.GetUserId(), requestId, request.Approved.Value, request.Note?.Trim(), http.RequestAborted);
            return reviewed ? Results.NoContent() : Results.NotFound();
        });

        group.MapGet("/providers", (
            HttpContext http, IConfiguration configuration, ProviderKeyVault keys) =>
        {
            if (!AdminAccess.IsAdmin(http.User, configuration))
            {
                return Results.Forbid();
            }

            return Results.Json(keys.GetStatuses());
        });

        group.MapPut("/providers/{provider}", async (
            string provider, SetProviderKeyRequest request, HttpContext http,
            IConfiguration configuration, ProviderKeyVault keys) =>
        {
            if (!AdminAccess.IsAdmin(http.User, configuration))
            {
                return Results.Forbid();
            }
            string? providerName = ProviderNames.FirstOrDefault(
                name => name.Equals(provider, StringComparison.OrdinalIgnoreCase));
            if (providerName is null || !ProviderKeyVault.IsValidSingleKey(request.ApiKey))
            {
                return ApiError.Create(
                    StatusCodes.Status400BadRequest, "invalid_provider_key",
                    "Choose a supported provider and enter one trimmed API key of 4096 characters or fewer, without whitespace or commas.");
            }

            await keys.SetKeyAsync(providerName, request.ApiKey!, http.User.GetUserId(), http.RequestAborted);
            return Results.NoContent();
        });

        group.MapDelete("/providers/{provider}/{keyId:int}", async (
            string provider, int keyId, HttpContext http,
            IConfiguration configuration, ProviderKeyVault keys) =>
        {
            if (!AdminAccess.IsAdmin(http.User, configuration))
            {
                return Results.Forbid();
            }
            string? providerName = ProviderNames.FirstOrDefault(
                name => name.Equals(provider, StringComparison.OrdinalIgnoreCase));
            if (providerName is null || keyId < 1)
            {
                return ApiError.Create(StatusCodes.Status400BadRequest, "invalid_provider_key", "Choose a supported provider and key.");
            }

            bool deleted = await keys.DeleteKeyAsync(
                providerName, keyId, http.User.GetUserId(), http.RequestAborted);
            return deleted ? Results.NoContent() : Results.NotFound();
        });

        group.MapDelete("/providers/{provider}", async (
            string provider, HttpContext http,
            IConfiguration configuration, ProviderKeyVault keys) =>
        {
            if (!AdminAccess.IsAdmin(http.User, configuration))
            {
                return Results.Forbid();
            }
            string? providerName = ProviderNames.FirstOrDefault(
                name => name.Equals(provider, StringComparison.OrdinalIgnoreCase));
            if (providerName is null)
            {
                return ApiError.Create(StatusCodes.Status400BadRequest, "invalid_provider", "Choose a supported provider.");
            }

            await keys.DeleteAllKeysAsync(providerName, http.User.GetUserId(), http.RequestAborted);
            return Results.NoContent();
        });
    }
}
