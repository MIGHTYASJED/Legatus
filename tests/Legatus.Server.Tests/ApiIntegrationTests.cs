using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Legatus.Server.Ai;
using Microsoft.Extensions.DependencyInjection;

namespace Legatus.Server.Tests;

public sealed class ApiIntegrationTests(SqlServerFixture fixture) : IClassFixture<SqlServerFixture>
{
    [SqlFact]
    public async Task DesktopHostedWebUiServesItsHtmlCssAndJavaScript()
    {
        using var client = fixture.CreateClient();

        var page = await client.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Contains("text/html", page.Content.Headers.ContentType?.MediaType);

        foreach (string assetPath in new[] { "/css/style.css", "/js/bridge.js", "/js/app.js" })
        {
            var asset = await client.GetAsync(assetPath);
            Assert.Equal(HttpStatusCode.OK, asset.StatusCode);
            Assert.True((await asset.Content.ReadAsByteArrayAsync()).Length > 0, $"{assetPath} should not be empty.");
        }
    }

    [SqlFact]
    public async Task SignupVerificationAndPasswordResetWorkWithLocalEmailDouble()
    {
        string email = $"reset-{Guid.NewGuid():N}@example.test";
        const string oldPassword = "Legatus-Old-Password-42!";
        const string newPassword = "Legatus-New-Password-53!";
        using var client = fixture.CreateClient();

        var signup = await client.PostAsJsonAsync("/api/auth/signup", new
        {
            fullName = "Reset Test User",
            email,
            password = oldPassword
        });
        Assert.Equal(HttpStatusCode.NoContent, signup.StatusCode);

        var verification = await client.PostAsJsonAsync("/api/auth/verify", new
        {
            email,
            code = fixture.EmailSender.GetLatestCode(email)
        });
        Assert.Equal(HttpStatusCode.OK, verification.StatusCode);

        var resetRequest = await client.PostAsJsonAsync("/api/auth/password-reset/request", new { email });
        Assert.Equal(HttpStatusCode.NoContent, resetRequest.StatusCode);

        var reset = await client.PostAsJsonAsync("/api/auth/password-reset/confirm", new
        {
            email,
            code = fixture.EmailSender.GetLatestCode(email),
            newPassword
        });
        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);

        using var oldLoginClient = fixture.Factory!.CreateClient();
        var oldLogin = await oldLoginClient.PostAsJsonAsync("/api/auth/login", new { email, password = oldPassword });
        Assert.Equal(HttpStatusCode.Unauthorized, oldLogin.StatusCode);

        using var newLoginClient = fixture.Factory!.CreateClient();
        var newLogin = await newLoginClient.PostAsJsonAsync("/api/auth/login", new { email, password = newPassword });
        Assert.Equal(HttpStatusCode.OK, newLogin.StatusCode);
    }

    [SqlFact]
    public async Task ThirteenthFailedLoginRequiresAdminApproval()
    {
        (HttpClient userClient, string email, string password) = await fixture.CreateVerifiedUserAsync();
        using (userClient)
        {
            for (int attempt = 1; attempt <= 13; attempt++)
            {
                var response = await userClient.PostAsJsonAsync("/api/auth/login", new
                {
                    email,
                    password = $"wrong-password-{attempt}"
                });
                Assert.Equal(attempt == 13 ? HttpStatusCode.Forbidden : HttpStatusCode.Unauthorized, response.StatusCode);
            }

            int userId = await fixture.GetUserIdAsync(email);
            using var adminClient = await fixture.SignInAdminAsync();
            var approval = await adminClient.PutAsJsonAsync(
                $"/api/admin/blocked-users/{userId}",
                new { approved = true });
            Assert.Equal(HttpStatusCode.NoContent, approval.StatusCode);

            var login = await userClient.PostAsJsonAsync("/api/auth/login", new { email, password });
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        }
    }

    [SqlFact]
    public async Task MalformedStateWithoutModeratorReturnsClearBadRequest()
    {
        (HttpClient client, _, _) = await fixture.CreateVerifiedUserAsync();
        using (client)
        {
            var malformedState = new JsonObject
            {
                ["v"] = 3,
                ["user"] = new JsonObject(),
                ["agents"] = new JsonObject(),
                ["aboutYou"] = new JsonArray(),
                ["defaultRoster"] = new JsonArray(),
                ["projects"] = new JsonArray(),
                ["chats"] = new JsonArray()
            };

            var response = await client.PutAsJsonAsync("/api/state", malformedState);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

            using JsonDocument body = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
            Assert.Equal("invalid_state", body.RootElement.GetProperty("code").GetString());
            Assert.Contains("Moderator", body.RootElement.GetProperty("message").GetString(), StringComparison.Ordinal);
        }
    }

    [SqlFact]
    public async Task ValidStateCanBeSavedAndLoaded()
    {
        (HttpClient client, _, _) = await fixture.CreateVerifiedUserAsync();
        using (client)
        {
            var state = new JsonObject
            {
                ["v"] = 3,
                ["user"] = new JsonObject { ["name"] = "Test User" },
                ["agents"] = new JsonObject
                {
                    ["moderator"] = new JsonObject { ["mod"] = true }
                },
                ["aboutYou"] = new JsonArray(),
                ["defaultRoster"] = new JsonArray("moderator"),
                ["projects"] = new JsonArray(),
                ["chats"] = new JsonArray()
            };

            var save = await client.PutAsJsonAsync("/api/state", state);
            Assert.Equal(HttpStatusCode.NoContent, save.StatusCode);

            using var loaded = await client.GetAsync("/api/state");
            Assert.Equal(HttpStatusCode.OK, loaded.StatusCode);
            using JsonDocument body = await JsonDocument.ParseAsync(await loaded.Content.ReadAsStreamAsync());
            Assert.Equal(3, body.RootElement.GetProperty("v").GetInt32());
            Assert.True(body.RootElement.GetProperty("agents").GetProperty("moderator").GetProperty("mod").GetBoolean());
        }
    }

    [SqlFact]
    public async Task BillingEvidenceCanBeSubmittedReviewedAndRetrieved()
    {
        (HttpClient userClient, _, _) = await fixture.CreateVerifiedUserAsync();
        using (userClient)
        using (var adminClient = await fixture.SignInAdminAsync())
        {
            using var form = new MultipartFormDataContent();
            form.Add(new StringContent("Pro"), "plan");
            form.Add(new StringContent("test-transaction"), "transactionReference");
            var image = new ByteArrayContent([137, 80, 78, 71, 13, 10, 26, 10]);
            image.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            form.Add(image, "evidence", "payment.png");

            var submission = await userClient.PostAsync("/api/billing/requests", form);
            Assert.Equal(HttpStatusCode.Created, submission.StatusCode);
            using JsonDocument created = await JsonDocument.ParseAsync(await submission.Content.ReadAsStreamAsync());
            long requestId = created.RootElement.GetProperty("requestId").GetInt64();

            using JsonDocument pending = await JsonDocument.ParseAsync(
                await (await adminClient.GetAsync("/api/admin/billing/requests")).Content.ReadAsStreamAsync());
            Assert.Contains(pending.RootElement.EnumerateArray(),
                request => request.GetProperty("requestId").GetInt64() == requestId);

            var evidence = await adminClient.GetByteArrayAsync($"/api/admin/billing/requests/{requestId}/evidence");
            Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, evidence);

            var review = await adminClient.PutAsJsonAsync(
                $"/api/admin/billing/requests/{requestId}",
                new { approved = true, note = "Local integration test approval" });
            Assert.Equal(HttpStatusCode.NoContent, review.StatusCode);

            using JsonDocument billing = await JsonDocument.ParseAsync(
                await (await userClient.GetAsync("/api/billing")).Content.ReadAsStreamAsync());
            Assert.Equal("Pro", billing.RootElement.GetProperty("usage").GetProperty("plan").GetString());
            Assert.Equal("Approved", billing.RootElement.GetProperty("requests")[0].GetProperty("status").GetString());
        }
    }

    [SqlFact]
    public async Task ProviderKeyLifecyclePersistsOnlyProtectedValue()
    {
        using var adminClient = await fixture.SignInAdminAsync();
        string apiKey = $"local-test-key-{Guid.NewGuid():N}";

        var setKey = await adminClient.PutAsJsonAsync("/api/admin/providers/Claude", new { apiKey });
        Assert.Equal(HttpStatusCode.NoContent, setKey.StatusCode);

        using JsonDocument statuses = await JsonDocument.ParseAsync(
            await (await adminClient.GetAsync("/api/admin/providers")).Content.ReadAsStreamAsync());
        JsonElement claude = statuses.RootElement.EnumerateArray()
            .Single(provider => provider.GetProperty("provider").GetString() == "Claude");
        JsonElement keySummary = claude.GetProperty("keys").EnumerateArray().Single();
        int keyId = keySummary.GetProperty("keyId").GetInt32();
        Assert.DoesNotContain(apiKey, keySummary.GetProperty("maskedPreview").GetString(), StringComparison.Ordinal);

        string? ciphertext = await fixture.GetProviderKeyCiphertextAsync(keyId);
        Assert.NotNull(ciphertext);
        Assert.DoesNotContain(apiKey, ciphertext, StringComparison.Ordinal);

        var vault = fixture.Factory!.Services.GetRequiredService<ProviderKeyVault>();
        await vault.InitializeAsync();
        Assert.Contains(vault.GetAllApiKeys("Claude"), key => key.PlainKey == apiKey);

        var delete = await adminClient.DeleteAsync($"/api/admin/providers/Claude/{keyId}");
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.DoesNotContain(vault.GetAllApiKeys("Claude"), key => key.PlainKey == apiKey);
    }

    [SqlFact]
    public async Task FeatureMigrationsCreateExpectedSchemaAndLockoutMigrationIsIdempotent()
    {
        Assert.Equal(1, await fixture.ExecuteScalarAsync("SELECT CASE WHEN COL_LENGTH('dbo.Users', 'FailedLoginAttempts') IS NULL THEN 0 ELSE 1 END;"));
        Assert.Equal(1, await fixture.ExecuteScalarAsync("SELECT CASE WHEN OBJECT_ID('dbo.ProviderApiKeyEntries', 'U') IS NULL THEN 0 ELSE 1 END;"));
        Assert.Equal(1, await fixture.ExecuteScalarAsync("SELECT CASE WHEN OBJECT_ID('dbo.BillingRequests', 'U') IS NULL THEN 0 ELSE 1 END;"));
        Assert.Equal(1, await fixture.ExecuteScalarAsync("SELECT CASE WHEN OBJECT_ID('dbo.AdminAuditLog', 'U') IS NULL THEN 0 ELSE 1 END;"));

        await fixture.ReapplyMigrationAsync("10_login_lockout.sql");
        Assert.Equal(1, await fixture.ExecuteScalarAsync("SELECT CASE WHEN COL_LENGTH('dbo.Users', 'FailedLoginAttempts') IS NULL THEN 0 ELSE 1 END;"));
    }
}
