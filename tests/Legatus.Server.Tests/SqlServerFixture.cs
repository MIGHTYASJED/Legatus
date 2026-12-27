using System.Text.RegularExpressions;
using System.Net.Http.Json;
using Legatus.Server.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Legatus.Server.Tests;

public sealed class SqlServerFixture : IAsyncLifetime
{
    private const string AdminPassword = "Legatus-Test-Admin-Password-92!";
    private readonly string _keyRingPath = Path.Combine(Path.GetTempPath(), $"legatus-test-keys-{Guid.NewGuid():N}");
    private readonly List<WebApplicationFactory<Program>> _additionalFactories = [];
    private string? _masterConnectionString;
    private bool _databaseCreated;

    public string DatabaseName { get; } = $"Legatus_Test_{Guid.NewGuid():N}";
    private string AdminEmail { get; } = $"admin-{Guid.NewGuid():N}@example.test";
    public string? ConnectionString { get; private set; }
    public RecordingEmailSender EmailSender { get; } = new();
    public WebApplicationFactory<Program>? Factory { get; private set; }
    public bool IsAvailable => Factory is not null;

    public async Task InitializeAsync()
    {
        string? configuredConnectionString = Environment.GetEnvironmentVariable("LEGATUS_TEST_SQL_CONNECTION_STRING");
        if (string.IsNullOrWhiteSpace(configuredConnectionString))
        {
            return;
        }

        var master = new SqlConnectionStringBuilder(configuredConnectionString);
        if (!string.Equals(master.InitialCatalog, "master", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("The test SQL connection string must specify Database=master. The test harness creates and drops only its uniquely named disposable database.");
        }

        _masterConnectionString = master.ConnectionString;
        try
        {
            await CreateDatabaseAsync();
            await ApplyMigrationsAsync();
            await VerifyMigratedSchemaAsync();
            Directory.CreateDirectory(_keyRingPath);

            var factory = Factory = CreateFactory();
            using var client = factory.CreateClient();
            var signup = await client.PostAsJsonAsync("/api/auth/signup", new
            {
                fullName = "Test Administrator",
                email = AdminEmail,
                password = AdminPassword
            });
            signup.EnsureSuccessStatusCode();

            var verification = await client.PostAsJsonAsync("/api/auth/verify", new
            {
                email = AdminEmail,
                code = EmailSender.GetLatestCode(AdminEmail)
            });
            verification.EnsureSuccessStatusCode();
        }
        catch
        {
            await DisposeAsync();
            throw;
        }
    }

    public async Task DisposeAsync()
    {
        Factory?.Dispose();
        Factory = null;
        foreach (WebApplicationFactory<Program> factory in _additionalFactories)
        {
            factory.Dispose();
        }
        _additionalFactories.Clear();

        if (_databaseCreated && _masterConnectionString is not null)
        {
            SqlConnection.ClearAllPools();
            await using var connection = new SqlConnection(_masterConnectionString);
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = $"ALTER DATABASE [{DatabaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{DatabaseName}];";
            await command.ExecuteNonQueryAsync();
            _databaseCreated = false;
        }

        if (Directory.Exists(_keyRingPath))
        {
            Directory.Delete(_keyRingPath, recursive: true);
        }
    }

    public HttpClient CreateClient()
    {
        EnsureAvailable();
        var factory = CreateFactory();
        _additionalFactories.Add(factory);
        return factory.CreateClient();
    }

    public async Task<(HttpClient Client, string Email, string Password)> CreateVerifiedUserAsync()
    {
        string email = $"user-{Guid.NewGuid():N}@example.test";
        const string password = "Legatus-Test-User-Password-42!";
        var client = CreateClient();

        var signup = await client.PostAsJsonAsync("/api/auth/signup", new
        {
            fullName = "Test User",
            email,
            password
        });
        signup.EnsureSuccessStatusCode();

        var verification = await client.PostAsJsonAsync("/api/auth/verify", new
        {
            email,
            code = EmailSender.GetLatestCode(email)
        });
        verification.EnsureSuccessStatusCode();

        return (client, email, password);
    }

    public async Task<HttpClient> SignInAdminAsync()
    {
        EnsureAvailable();
        var client = Factory!.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new
        {
            email = AdminEmail,
            password = AdminPassword
        });
        if (!response.IsSuccessStatusCode)
        {
            client.Dispose();
            throw new InvalidOperationException($"Could not sign in the test administrator: {(int)response.StatusCode}.");
        }

        return client;
    }

    public async Task<int> GetUserIdAsync(string email)
    {
        EnsureAvailable();
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT UserId FROM dbo.Users WHERE Email = @email;";
        command.Parameters.AddWithValue("@email", email);
        object? value = await command.ExecuteScalarAsync();
        return Convert.ToInt32(value);
    }

    public async Task<string?> GetProviderKeyCiphertextAsync(int keyId)
    {
        EnsureAvailable();
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT ProtectedValue FROM dbo.ProviderApiKeyEntries WHERE KeyId = @keyId;";
        command.Parameters.AddWithValue("@keyId", keyId);
        object? value = await command.ExecuteScalarAsync();
        return value as string;
    }

    public async Task<int> ExecuteScalarAsync(string sql)
    {
        EnsureAvailable();
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        object? value = await command.ExecuteScalarAsync();
        return Convert.ToInt32(value);
    }

    public async Task ReapplyMigrationAsync(string migrationFile)
    {
        string scriptPath = Path.Combine(FindRepositoryRoot(), "database", migrationFile);
        await RunMigrationScriptAsync(await File.ReadAllTextAsync(scriptPath));
    }

    private async Task CreateDatabaseAsync()
    {
        await using var connection = new SqlConnection(_masterConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"CREATE DATABASE [{DatabaseName}];";
        await command.ExecuteNonQueryAsync();
        _databaseCreated = true;

        var database = new SqlConnectionStringBuilder(_masterConnectionString)
        {
            InitialCatalog = DatabaseName,
            ApplicationName = "Legatus disposable integration tests"
        };
        ConnectionString = database.ConnectionString;
    }

    private async Task ApplyMigrationsAsync()
    {
        string databaseDirectory = Path.Combine(FindRepositoryRoot(), "database");
        string[] migrations = Directory.GetFiles(databaseDirectory, "*.sql")
            .Where(path => Regex.IsMatch(Path.GetFileName(path), @"^(0[2-9]|10)_"))
            .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        foreach (string migration in migrations)
        {
            await RunMigrationScriptAsync(await File.ReadAllTextAsync(migration));
        }
    }

    private async Task RunMigrationScriptAsync(string script)
    {
        string databaseName = DatabaseName.Replace("]", "]]", StringComparison.Ordinal);
        string targetScript = Regex.Replace(
            script,
            @"(?im)^\s*USE\s+\[?Legatus\]?\s*;\s*$",
            $"USE [{databaseName}];");

        foreach (string batch in Regex.Split(targetScript, @"(?im)^\s*GO\s*(?:--.*)?$"))
        {
            if (string.IsNullOrWhiteSpace(batch))
            {
                continue;
            }

            await using var connection = new SqlConnection(ConnectionString);
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = batch;
            command.CommandTimeout = 120;
            await command.ExecuteNonQueryAsync();
        }
    }

    private async Task VerifyMigratedSchemaAsync()
    {
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT DB_NAME(), CASE WHEN COL_LENGTH('dbo.Users', 'FailedLoginAttempts') IS NULL THEN 0 ELSE 1 END;";
        await using var reader = await command.ExecuteReaderAsync();
        await reader.ReadAsync();
        if (reader.GetInt32(1) != 1)
        {
            throw new InvalidOperationException($"Migration 10 did not add FailedLoginAttempts to disposable database '{reader.GetString(0)}'.");
        }
    }

    private WebApplicationFactory<Program> CreateFactory() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, configuration) =>
            {
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:Legatus"] = ConnectionString,
                    ["Admin:Email"] = AdminEmail,
                    ["Billing:BankAccountNumber"] = "TEST-ACCOUNT-ONLY",
                    ["DataProtection:KeyRingPath"] = _keyRingPath
                });
            });
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IEmailSender>();
                services.AddSingleton<IEmailSender>(EmailSender);
            });
        });

    private void EnsureAvailable()
    {
        if (!IsAvailable)
        {
            throw new InvalidOperationException("Set LEGATUS_TEST_SQL_CONNECTION_STRING to run SQL integration tests.");
        }
    }

    private static string FindRepositoryRoot()
    {
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Legatus.sln"))
                && Directory.Exists(Path.Combine(directory.FullName, "database")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException("Could not locate the Legatus repository root from the test output directory.");
    }
}

public sealed class RecordingEmailSender : IEmailSender
{
    private readonly List<(string To, string Subject, string Body)> _messages = [];
    private readonly object _sync = new();

    public Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken = default)
    {
        lock (_sync)
        {
            _messages.Add((to, subject, body));
        }

        return Task.CompletedTask;
    }

    public string GetLatestCode(string to)
    {
        lock (_sync)
        {
            var message = _messages.LastOrDefault(item => string.Equals(item.To, to, StringComparison.OrdinalIgnoreCase));
            if (message == default)
            {
                throw new InvalidOperationException($"No test email was sent to {to}.");
            }

            Match match = Regex.Match(message.Body, @"(?<!\d)\d{6}(?!\d)");
            if (!match.Success)
            {
                throw new InvalidOperationException($"The test email to {to} did not contain a six-digit verification code.");
            }

            return match.Value;
        }
    }
}
