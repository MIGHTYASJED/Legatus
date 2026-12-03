using System.Security.Claims;

namespace Legatus.Server.Auth;

public static class ClaimsPrincipalExtensions
{
    /// <summary>The signed-in user's id, read from the sign-in cookie.</summary>
    public static int GetUserId(this ClaimsPrincipal user) =>
        int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
