using System.Security.Claims;
using System.Text.Json;
using Legatus.Server.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OAuth;

namespace Legatus.Server.Auth;

/// <summary>
/// "Continue with Google". Google sends the person back with their profile; this turns it into
/// a Legatus account (found by email, or created) and the same cookie a password sign-in gets.
/// </summary>
public static class GoogleSignIn
{
    /// <summary>Runs after Google confirms who the person is, before the cookie is written.</summary>
    public static async Task OnCreatingTicketAsync(OAuthCreatingTicketContext context)
    {
        string email = (context.Principal?.FindFirstValue(ClaimTypes.Email) ?? "").Trim().ToLowerInvariant();
        if (email.Length == 0 || !IsEmailVerified(context.User))
        {
            // Handled by OnRemoteFailureAsync below.
            throw new AuthenticationFailureException("Google did not share a verified email address.");
        }

        string name = (context.Principal?.FindFirstValue(ClaimTypes.Name) ?? "").Trim();
        if (name.Length < 2)
        {
            name = email.Split('@')[0];
        }

        var users = context.HttpContext.RequestServices.GetRequiredService<UserRepository>();
        int userId;
        try
        {
            userId = await users.SignInWithGoogleAsync(email, name);
        }
        catch (AccountSuspendedException ex)
        {
            throw new AuthenticationFailureException(ex.Message, ex);
        }

        // Replace Google's claims with ours, so the cookie looks exactly like a password sign-in.
        context.Principal = AuthEndpoints.CreatePrincipal(userId, email);
    }

    /// <summary>Cancelled at Google, or something went wrong: back to the sign-in page with a message.</summary>
    public static Task OnRemoteFailureAsync(RemoteFailureContext context)
    {
        var logger = context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(GoogleSignIn));
        logger.LogWarning("Google sign-in failed: {Message}", context.Failure?.Message);

        context.Response.Redirect("/?signin=google_failed#login");
        context.HandleResponse();
        return Task.CompletedTask;
    }

    // Google's profile calls it "email_verified" (older versions: "verified_email").
    private static bool IsEmailVerified(JsonElement profile) =>
        (profile.TryGetProperty("email_verified", out JsonElement value) || profile.TryGetProperty("verified_email", out value))
        && value.ValueKind == JsonValueKind.True;
}
