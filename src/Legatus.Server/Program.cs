using System.Security.Claims;
using System.Security.Cryptography.X509Certificates;
using System.Threading.RateLimiting;
using Legatus.Server;
using Legatus.Server.Ai;
using Legatus.Server.Auth;
using Legatus.Server.Data;
using Legatus.Server.State;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;

var builder = WebApplication.CreateBuilder(args);

// ---------- Services ----------

// Database access
builder.Services.AddSingleton<Database>();
builder.Services.AddSingleton<UserRepository>();
builder.Services.AddSingleton<StateRepository>();
builder.Services.AddSingleton<AdminRepository>();
builder.Services.AddSingleton<BillingRepository>();
builder.Services.AddSingleton<PlanUsageService>();

// Accounts
builder.Services.AddSingleton<PasswordHasher>();
builder.Services.Configure<EmailOptions>(builder.Configuration.GetSection("Email"));
builder.Services.AddSingleton<IEmailSender, EmailSender>();
builder.Services.AddSingleton<EmailVerification>();
builder.Services.AddSingleton<PasswordResetService>();
IDataProtectionBuilder dataProtection = builder.Services.AddDataProtection().SetApplicationName("Legatus");
string? keyRingPath = builder.Configuration["DataProtection:KeyRingPath"];
if (builder.Environment.IsProduction())
{
    if (string.IsNullOrWhiteSpace(keyRingPath) || !Path.IsPathFullyQualified(keyRingPath))
    {
        throw new InvalidOperationException(
            "Production requires DataProtection:KeyRingPath to be an absolute, durable directory shared by all server instances.");
    }

    string? certificateThumbprint = builder.Configuration["DataProtection:CertificateThumbprint"]?
        .Replace(" ", "", StringComparison.Ordinal);
    if (string.IsNullOrWhiteSpace(certificateThumbprint))
    {
        throw new InvalidOperationException(
            "Production requires DataProtection:CertificateThumbprint for a private-key certificate in LocalMachine\\My.");
    }

    using var certificateStore = new X509Store(StoreName.My, StoreLocation.LocalMachine);
    certificateStore.Open(OpenFlags.ReadOnly);
    X509Certificate2? certificate = certificateStore.Certificates
        .Find(X509FindType.FindByThumbprint, certificateThumbprint, validOnly: true)
        .Cast<X509Certificate2>()
        .FirstOrDefault(candidate => candidate.HasPrivateKey);
    if (certificate is null)
    {
        throw new InvalidOperationException(
            $"The Data Protection certificate '{certificateThumbprint}' was not found with a private key in LocalMachine\\My.");
    }

    Directory.CreateDirectory(keyRingPath);
    dataProtection
        .PersistKeysToFileSystem(new DirectoryInfo(keyRingPath))
        .ProtectKeysWithCertificate(certificate);
}
else if (!string.IsNullOrWhiteSpace(keyRingPath))
{
    Directory.CreateDirectory(keyRingPath);
    dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keyRingPath));
}

builder.Services.AddSingleton<ProviderKeyVault>();
AuthenticationBuilder authentication = builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "legatus.auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.ExpireTimeSpan = TimeSpan.FromDays(30);
        options.SlidingExpiration = true;

        // This is an API: answer 401 instead of redirecting to a login page.
        options.Events.OnRedirectToLogin = context =>
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        };

        // On every request, check the cookie's account still exists.
        options.Events.OnValidatePrincipal = CheckUserStillExistsAsync;
    });

// "Continue with Google" is only switched on when a Google OAuth client id and secret are set.
string googleClientId = builder.Configuration["Authentication:Google:ClientId"] ?? "";
string googleClientSecret = builder.Configuration["Authentication:Google:ClientSecret"] ?? "";
if (googleClientId.Length > 0 && googleClientSecret.Length > 0)
{
    authentication.AddGoogle(options =>
    {
        options.ClientId = googleClientId;
        options.ClientSecret = googleClientSecret;
        // Google comes back with a normal link (GET), so Lax is enough, and it also works on http://localhost.
        options.CorrelationCookie.SameSite = SameSiteMode.Lax;
        options.Events.OnCreatingTicket = GoogleSignIn.OnCreatingTicketAsync;
        options.Events.OnRemoteFailure = GoogleSignIn.OnRemoteFailureAsync;
    });
}
builder.Services.AddAuthorization();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    // Rate-limit other auth endpoints; sign-in uses the per-account 13-attempt lockout.
    options.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(
        partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        factory: _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));

    // At most 60 AI calls per minute for one account, so nobody can spend your API credit without limit.
    // (A debate with 3 agents and 1 round uses about 8 calls.)
    options.AddPolicy("ai", context => RateLimitPartition.GetFixedWindowLimiter(
        partitionKey: context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous",
        factory: _ => new FixedWindowRateLimiterOptions { PermitLimit = 60, Window = TimeSpan.FromMinutes(1) }));

    // Memory ranking runs before every agent reply, so it gets its own limit and never uses up the "ai" one.
    options.AddPolicy("recall", context => RateLimitPartition.GetFixedWindowLimiter(
        partitionKey: context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous",
        factory: _ => new FixedWindowRateLimiterOptions { PermitLimit = 120, Window = TimeSpan.FromMinutes(1) }));

    options.AddPolicy("admin", context => RateLimitPartition.GetFixedWindowLimiter(
        partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        factory: _ => new FixedWindowRateLimiterOptions { PermitLimit = 120, Window = TimeSpan.FromMinutes(1) }));

    options.AddPolicy("billing", context => RateLimitPartition.GetFixedWindowLimiter(
        partitionKey: context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous",
        factory: _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1) }));
});

// AI providers. Which one is tried first is set by "Ai:Order" in appsettings.json.
builder.Services.Configure<AiOptions>(builder.Configuration.GetSection("Ai"));
builder.Services.AddHttpClient();
builder.Services.AddSingleton<IAiProvider, ClaudeProvider>();
builder.Services.AddSingleton<IAiProvider, GeminiProvider>();
builder.Services.AddSingleton<IAiProvider, GroqProvider>();
builder.Services.AddSingleton<IAiProvider, OpenRouterProvider>();
builder.Services.AddSingleton<AiGateway>();
builder.Services.AddSingleton<EmbeddingService>();
builder.Services.AddSingleton<Transcriber>();

// ---------- Pipeline ----------

var app = builder.Build();
await app.Services.GetRequiredService<ProviderKeyVault>().InitializeAsync();

app.UseDefaultFiles();   // "/" serves wwwroot/index.html
app.UseStaticFiles();    // the web page: index.html, css/, js/
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();    // after authentication, so the "ai" limit knows which account is calling

AuthEndpoints.Map(app);
StateEndpoints.Map(app);
AiEndpoints.Map(app);
BillingEndpoints.Map(app);
AdminEndpoints.Map(app);

app.Run();

// A cookie can outlive its account, for example after the database is rebuilt.
// Then it is rejected and the person has to sign in again.
static async Task CheckUserStillExistsAsync(CookieValidatePrincipalContext context)
{
    var users = context.HttpContext.RequestServices.GetRequiredService<UserRepository>();
    string? id = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
    string? email = context.Principal?.FindFirstValue(ClaimTypes.Email);

    if (!int.TryParse(id, out int userId) || email is null || !await users.ExistsAsync(userId, email))
    {
        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    }
}

public partial class Program
{
}
