using System.Security.Claims;

namespace Legatus.Server.Auth;

public static class AdminAccess
{
    public static bool IsAdmin(ClaimsPrincipal user, IConfiguration configuration)
    {
        string? configuredEmail = configuration["Admin:Email"];
        string? signedInEmail = user.FindFirstValue(ClaimTypes.Email);
        return !string.IsNullOrWhiteSpace(configuredEmail)
            && !string.IsNullOrWhiteSpace(signedInEmail)
            && string.Equals(configuredEmail.Trim(), signedInEmail.Trim(), StringComparison.OrdinalIgnoreCase);
    }
}
