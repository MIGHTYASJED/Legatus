namespace Legatus.Server;

/// <summary>Every API error has the same JSON shape: { "code": "...", "message": "..." }.</summary>
public static class ApiError
{
    public static IResult Create(int status, string code, string message) =>
        Results.Json(new { code, message }, statusCode: status);
}
