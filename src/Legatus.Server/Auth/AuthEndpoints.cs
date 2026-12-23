using System.Security.Claims;
using System.Text.RegularExpressions;
using Legatus.Server.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.Google;

namespace Legatus.Server.Auth;

// Fields are nullable because a client may leave one out; the endpoints treat a missing field as empty.
public sealed record SignUpRequest(string? FullName, string? Email, string? Password);
public sealed record SignInRequest(string? Email, string? Password, bool KeepSignedIn);
public sealed record VerifyRequest(string? Email, string? Code);
public sealed record ResendRequest(string? Email);
public sealed record SetPasswordRequest(string? CurrentPassword, string? NewPassword);
/// <summary>Requests a password reset code for an email address.</summary>
public sealed record PasswordResetRequest(string? Email);
/// <summary>Confirms a password reset code and sets the new password.</summary>
public sealed record ConfirmPasswordResetRequest(string? Email, string? Code, string? NewPassword);

/// <summary>
/// Sign up, verify the email, sign in (password or Google) and sign out.
/// A signed-in user carries an encrypted cookie.
/// </summary>
public static class AuthEndpoints
{
    // The same rules the sign-up form shows: a valid email, 8+ characters and one number.
    private static readonly Regex EmailPattern = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$");
    private static readonly Regex CodePattern = new(@"^\d{6}$");

    public static void Map(WebApplication app)
    {
        // Everything that checks a password or a code is rate limited (see Program.cs); sign-out never is.
        app.MapPost("/api/auth/signup", SignUpAsync).RequireRateLimiting("auth");
        app.MapPost("/api/auth/login", SignInAsync).RequireRateLimiting("auth");
        app.MapPost("/api/auth/verify", VerifyAsync).RequireRateLimiting("auth");
        app.MapPost("/api/auth/resend", ResendAsync).RequireRateLimiting("auth");
        app.MapPost("/api/auth/password-reset/request", RequestPasswordResetAsync).RequireRateLimiting("auth");
        app.MapPost("/api/auth/password-reset/confirm", ConfirmPasswordResetAsync).RequireRateLimiting("auth");
        app.MapPut("/api/auth/password", SetPasswordAsync)
            .RequireAuthorization()
            .RequireRateLimiting("auth");
        app.MapPost("/api/auth/logout", async (HttpContext http) =>
        {
            await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.NoContent();
        });

        // Tells the page whether "Continue with Google" is set up.
        app.MapGet("/api/auth/options", async (IAuthenticationSchemeProvider schemes) =>
            Results.Json(new { google = await IsGoogleSetUpAsync(schemes) }));

        // "Continue with Google": goes to Google, comes back to /signin-google, then to the app (see GoogleSignIn.cs).
        app.MapGet("/api/auth/google", async (IAuthenticationSchemeProvider schemes) =>
            await IsGoogleSetUpAsync(schemes)
                ? Results.Challenge(new AuthenticationProperties { RedirectUri = "/?signin=google", IsPersistent = true },
                                    [GoogleDefaults.AuthenticationScheme])
                : Results.Redirect("/#login"));

        // The signed-in account, for a first sign-in that has no saved data yet.
        app.MapGet("/api/auth/me", async (
            HttpContext http, UserRepository users, PlanUsageService plans, IConfiguration configuration) =>
        {
            var account = await users.GetAccountAsync(http.User.GetUserId());
            if (account is null)
            {
                return Results.Unauthorized();
            }

            PlanUsage usage = await plans.GetUsageAsync(http.User.GetUserId(), http.RequestAborted);
            return Results.Json(new
            {
                name = account.Value.FullName,
                email = account.Value.Email,
                plan = account.Value.PlanName,
                hasPassword = account.Value.HasPassword,
                isAdmin = AdminAccess.IsAdmin(http.User, configuration),
                usage,
            });
        }).RequireAuthorization();
    }

    /// <summary>Creates the account (not verified yet) and emails a 6-digit code. No cookie until the code is typed.</summary>
    private static async Task<IResult> SignUpAsync(
        SignUpRequest request, UserRepository users, PasswordHasher hasher, EmailVerification verification)
    {
        string email = (request.Email ?? "").Trim().ToLowerInvariant();
        string name = (request.FullName ?? "").Trim();
        string password = request.Password ?? "";

        if (name.Length < 2 || !EmailPattern.IsMatch(email) || password.Length < 8 || !password.Any(char.IsDigit))
        {
            return ApiError.Create(StatusCodes.Status400BadRequest, "invalid", "Check your name, email and password.");
        }

        int? userId = await users.CreateAsync(email, name, hasher.Hash(password));
        if (userId is null)
        {
            return ApiError.Create(StatusCodes.Status409Conflict, "email_taken", "An account with this email already exists. Sign in instead.");
        }

        // TooSoon means a code was sent seconds ago; that code still works.
        return await verification.SendCodeAsync(userId.Value, email) == SendCodeResult.Failed
            ? EmailFailed()
            : Results.NoContent();
    }

    private static async Task<IResult> SignInAsync(
        SignInRequest request, HttpContext http, UserRepository users, PasswordHasher hasher, EmailVerification verification)
    {
        string email = (request.Email ?? "").Trim().ToLowerInvariant();
        UserRecord? user = await users.FindByEmailAsync(email);

        if (user?.IsSuspended == true)
        {
            return ApiError.Create(
                StatusCodes.Status403Forbidden,
                "account_suspended",
                user.FailedLoginAttempts >= UserRepository.MaxFailedLoginAttempts
                    ? "This account is blocked after too many incorrect passwords. An administrator must approve access."
                    : "This account has been suspended. Contact the administrator.");
        }

        if (user is null || !hasher.Verify(request.Password ?? "", user.PasswordHash))
        {
            if (user is null)
            {
                return ApiError.Create(
                    StatusCodes.Status401Unauthorized,
                    "wrong_password",
                    "Email or password is incorrect. If you created this account with Google, sign in with Google first, then set a password from your profile menu → Settings.");
            }

            FailedLoginResult? failure = await users.RecordFailedLoginAsync(user.UserId);
            if (failure is null || failure.IsBlocked)
            {
                return ApiError.Create(
                    StatusCodes.Status403Forbidden,
                    "account_locked",
                    "This account is blocked after 13 incorrect passwords. An administrator must approve access.");
            }

            string message = "Email or password is incorrect. If you created this account with Google, sign in with Google first, then set a password from your profile menu → Settings.";
            return failure.Attempts == UserRepository.MaxFailedLoginAttempts - 1
                ? Results.Json(
                    new
                    {
                        code = "wrong_password",
                        message,
                        attempts = failure.Attempts,
                    },
                    statusCode: StatusCodes.Status401Unauthorized)
                : ApiError.Create(StatusCodes.Status401Unauthorized, "wrong_password", message);
        }

        if (!user.EmailVerified)
        {
            if (await verification.SendCodeAsync(user.UserId, email) == SendCodeResult.Failed)
            {
                return EmailFailed();
            }
            return ApiError.Create(StatusCodes.Status403Forbidden, "not_verified", "Verify your email first. We sent you a code.");
        }

        await users.RecordLoginAsync(user.UserId);
        await SignInCookieAsync(http, user.UserId, email, request.KeepSignedIn);
        return Results.Json(new { name = user.FullName });
    }

    private static async Task<IResult> SetPasswordAsync(
        SetPasswordRequest request, HttpContext http, UserRepository users, PasswordHasher hasher)
    {
        string? email = http.User.FindFirstValue(ClaimTypes.Email);
        if (email is null)
        {
            return Results.Unauthorized();
        }

        UserRecord? user = await users.FindByEmailAsync(email);
        if (user is null || user.UserId != http.User.GetUserId() || user.IsSuspended)
        {
            return Results.Unauthorized();
        }

        string newPassword = request.NewPassword ?? "";
        if (newPassword.Length < 8 || !newPassword.Any(char.IsDigit))
        {
            return ApiError.Create(
                StatusCodes.Status400BadRequest,
                "invalid_password",
                "The new password must be at least 8 characters and include a number.");
        }

        if (!string.Equals(user.PasswordHash, UserRepository.NoPassword, StringComparison.Ordinal)
            && !hasher.Verify(request.CurrentPassword ?? "", user.PasswordHash))
        {
            return ApiError.Create(
                StatusCodes.Status400BadRequest,
                "wrong_current_password",
                "Your current password is incorrect.");
        }

        bool updated = await users.SetPasswordAsync(
            user.UserId, user.PasswordHash, hasher.Hash(newPassword));
        return updated
            ? Results.NoContent()
            : ApiError.Create(
                StatusCodes.Status409Conflict,
                "password_changed",
                "Your password changed in another request. Reload Settings and try again.");
    }

    /// <summary>Checks the 6-digit code. When it is right, the email is verified and the user is signed in.</summary>
    private static async Task<IResult> VerifyAsync(
        VerifyRequest request, HttpContext http, UserRepository users, EmailVerification verification)
    {
        string email = (request.Email ?? "").Trim().ToLowerInvariant();
        string code = (request.Code ?? "").Trim();
        UserRecord? user = await users.FindByEmailAsync(email);

        if (user is null)
        {
            return ApiError.Create(StatusCodes.Status400BadRequest, "no_account", "Sign up again to get a new code.");
        }
        if (user.IsSuspended)
        {
            return ApiError.Create(StatusCodes.Status403Forbidden, "account_suspended", "This account has been suspended. Contact the administrator.");
        }
        if (user.EmailVerified)
        {
            return ApiError.Create(StatusCodes.Status409Conflict, "already_verified", "This email is already verified. Sign in instead.");
        }

        CheckCodeResult result = CodePattern.IsMatch(code)
            ? await verification.CheckCodeAsync(user.UserId, code)
            : CheckCodeResult.Wrong;

        if (result == CheckCodeResult.Wrong)
        {
            return ApiError.Create(StatusCodes.Status400BadRequest, "wrong_code", "That code didn't match. Check the email and try again.");
        }
        if (result == CheckCodeResult.Expired)
        {
            return ApiError.Create(StatusCodes.Status400BadRequest, "code_expired", "This code has expired or was tried too many times. Click \"Resend code\".");
        }

        await users.RecordLoginAsync(user.UserId);
        await SignInCookieAsync(http, user.UserId, email, keepSignedIn: true);
        return Results.Json(new { name = user.FullName });
    }

    /// <summary>Sends a new code. Says nothing about whether the email has an account.</summary>
    private static async Task<IResult> ResendAsync(ResendRequest request, UserRepository users, EmailVerification verification)
    {
        string email = (request.Email ?? "").Trim().ToLowerInvariant();
        UserRecord? user = await users.FindByEmailAsync(email);
        if (user is null || user.EmailVerified)
        {
            return Results.NoContent();
        }

        return await verification.SendCodeAsync(user.UserId, email) switch
        {
            SendCodeResult.TooSoon => ApiError.Create(StatusCodes.Status429TooManyRequests, "too_soon", "A code was just sent. Wait 30 seconds before asking for another."),
            SendCodeResult.Failed => EmailFailed(),
            _ => Results.NoContent(),
        };
    }

    private static async Task<IResult> RequestPasswordResetAsync(
        PasswordResetRequest request,
        UserRepository users,
        PasswordResetService reset,
        CancellationToken cancellationToken)
    {
        string email = (request.Email ?? "").Trim().ToLowerInvariant();
        if (!EmailPattern.IsMatch(email))
        {
            return ApiError.Create(StatusCodes.Status400BadRequest, "invalid_email", "Enter a valid email address.");
        }

        UserRecord? user = await users.FindByEmailAsync(email);
        if (user is { EmailVerified: true, IsSuspended: false })
        {
            // Keep the response identical for known and unknown accounts to prevent account discovery.
            await reset.SendCodeAsync(user.UserId, email, cancellationToken);
        }

        return Results.NoContent();
    }

    private static async Task<IResult> ConfirmPasswordResetAsync(
        ConfirmPasswordResetRequest request,
        UserRepository users,
        PasswordHasher hasher,
        PasswordResetService reset,
        CancellationToken cancellationToken)
    {
        string email = (request.Email ?? "").Trim().ToLowerInvariant();
        string code = (request.Code ?? "").Trim();
        string newPassword = request.NewPassword ?? "";
        if (!EmailPattern.IsMatch(email)
            || !CodePattern.IsMatch(code)
            || newPassword.Length < 8
            || !newPassword.Any(char.IsDigit))
        {
            return ApiError.Create(
                StatusCodes.Status400BadRequest,
                "invalid_reset",
                "Enter a valid email, the 6-digit code, and a password of at least 8 characters that includes a number.");
        }

        UserRecord? user = await users.FindByEmailAsync(email);
        PasswordResetResult result = user is { EmailVerified: true, IsSuspended: false }
            ? await reset.ResetPasswordAsync(
                user.UserId, code, hasher.Hash(newPassword), cancellationToken)
            : PasswordResetResult.InvalidCode;

        return result == PasswordResetResult.Completed
            ? Results.NoContent()
            : ApiError.Create(
                StatusCodes.Status400BadRequest,
                "invalid_reset_code",
                "That reset code is invalid or expired. Request a new code and try again.");
    }

    /// <summary>The cookie's contents: the user's id and email.</summary>
    public static ClaimsPrincipal CreatePrincipal(int userId, string email)
    {
        // The email is stored too, so an old cookie can be recognised after the database is rebuilt
        // (see CheckUserStillExistsAsync in Program.cs).
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim(ClaimTypes.Email, email),
        };
        return new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
    }

    private static Task SignInCookieAsync(HttpContext http, int userId, string email, bool keepSignedIn) =>
        // IsPersistent = false makes the cookie end when the browser closes ("Keep me signed in" unticked).
        http.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            CreatePrincipal(userId, email),
            new AuthenticationProperties { IsPersistent = keepSignedIn });

    private static IResult EmailFailed() =>
        ApiError.Create(StatusCodes.Status502BadGateway, "email_failed", "We couldn't send the email. Try again in a minute.");

    private static async Task<bool> IsGoogleSetUpAsync(IAuthenticationSchemeProvider schemes) =>
        await schemes.GetSchemeAsync(GoogleDefaults.AuthenticationScheme) is not null;
}
