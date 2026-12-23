using Microsoft.Data.SqlClient;

namespace Legatus.Server.Data;

public sealed record UserRecord(
    int UserId,
    string FullName,
    string PasswordHash,
    bool EmailVerified,
    bool IsSuspended,
    string PlanName,
    int FailedLoginAttempts);

/// <summary>Reads and writes rows in the Users table.</summary>
public sealed class UserRepository
{
    /// <summary>Stored as the password of accounts made with Google. It is not a valid hash, so no password matches it.</summary>
    public const string NoPassword = "google";
    public const int MaxFailedLoginAttempts = 13;

    private const int UniqueKeyViolation = 2627;   // SQL Server error number for a duplicate UNIQUE value

    private readonly Database _database;

    public UserRepository(Database database)
    {
        _database = database;
    }

    /// <summary>
    /// Creates an unverified user and returns the new id. If the email belongs to an account that was never
    /// verified, that account gets the new name and password instead (nobody has proved they own it yet).
    /// Returns null when the email belongs to a verified account.
    /// </summary>
    public async Task<int?> CreateAsync(string email, string fullName, string passwordHash)
    {
        await using var connection = await _database.OpenAsync();
        await using var command = Database.Command(connection, null,
            "EXEC dbo.usp_CreateUser @Email, @FullName, @PasswordHash",
            ("@Email", email), ("@FullName", fullName), ("@PasswordHash", passwordHash));

        try
        {
            return Convert.ToInt32(await command.ExecuteScalarAsync());
        }
        catch (SqlException ex) when (ex.Number == UniqueKeyViolation)
        {
            await using var replace = Database.Command(connection, null, """
                UPDATE dbo.Users SET FullName = @FullName, PasswordHash = @PasswordHash
                OUTPUT INSERTED.UserId
                WHERE Email = @Email AND EmailVerifiedAt IS NULL
                  -- not while a code is still valid: else someone could swap the password just
                  -- before the real owner types the code they were sent
                  AND NOT EXISTS (SELECT 1 FROM dbo.EmailCodes c
                                  WHERE c.UserId = dbo.Users.UserId AND c.ExpiresAt > SYSUTCDATETIME())
                """,
                ("@Email", email), ("@FullName", fullName), ("@PasswordHash", passwordHash));
            return await replace.ExecuteScalarAsync() is int userId ? userId : null;
        }
    }

    public async Task<UserRecord?> FindByEmailAsync(string email)
    {
        await using var connection = await _database.OpenAsync();
        await using var command = Database.Command(connection, null,
            "SELECT UserId, FullName, PasswordHash, CAST(CASE WHEN EmailVerifiedAt IS NULL THEN 0 ELSE 1 END AS BIT), IsSuspended, PlanName, FailedLoginAttempts FROM dbo.Users WHERE Email = @Email",
            ("@Email", email));

        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            return null;
        }

        return new UserRecord(
            reader.GetInt32(0),
            reader.GetString(1),
            reader.GetString(2),
            reader.GetBoolean(3),
            reader.GetBoolean(4),
            reader.GetString(5),
            reader.GetInt32(6));
    }

    public async Task<string?> GetNameAsync(int userId)
    {
        await using var connection = await _database.OpenAsync();
        await using var command = Database.Command(connection, null,
            "SELECT FullName FROM dbo.Users WHERE UserId = @UserId", ("@UserId", userId));
        return await command.ExecuteScalarAsync() as string;
    }

    public async Task<(string FullName, string Email, string PlanName, bool HasPassword)?> GetAccountAsync(int userId)
    {
        await using var connection = await _database.OpenAsync();
        await using var command = Database.Command(connection, null,
            """
            SELECT FullName, Email, PlanName,
                   CAST(CASE WHEN PasswordHash = @NoPassword THEN 0 ELSE 1 END AS BIT)
            FROM dbo.Users
            WHERE UserId = @UserId AND IsSuspended = 0
            """,
            ("@UserId", userId),
            ("@NoPassword", NoPassword));
        await using var reader = await command.ExecuteReaderAsync();
        return await reader.ReadAsync()
            ? (reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetBoolean(3))
            : null;
    }

    /// <summary>
    /// Google has confirmed this person owns the email. Signs them in to the account with that email,
    /// creating it first if needed, and returns its id.
    /// </summary>
    public async Task<int> SignInWithGoogleAsync(string email, string fullName)
    {
        UserRecord? existing = await FindByEmailAsync(email);
        if (existing?.IsSuspended == true)
        {
            throw new AccountSuspendedException();
        }

        int? userId = await MarkGoogleSignInAsync(email);
        if (userId is null)
        {
            await CreateAsync(email, fullName, NoPassword);
            userId = await MarkGoogleSignInAsync(email);
        }
        return userId ?? throw new InvalidOperationException("The Google account could not be saved.");
    }

    /// <summary>True when this id still belongs to this email (false after the database is rebuilt).</summary>
    public async Task<bool> ExistsAsync(int userId, string email)
    {
        await using var connection = await _database.OpenAsync();
        await using var command = Database.Command(connection, null,
            "SELECT COUNT(*) FROM dbo.Users WHERE UserId = @UserId AND Email = @Email AND IsSuspended = 0",
            ("@UserId", userId), ("@Email", email));
        return Convert.ToInt32(await command.ExecuteScalarAsync()) == 1;
    }

    public async Task RecordLoginAsync(int userId)
    {
        await using var connection = await _database.OpenAsync();
        await using var command = Database.Command(connection, null,
            "UPDATE dbo.Users SET LastLoginAt = SYSUTCDATETIME(), FailedLoginAttempts = 0 WHERE UserId = @UserId",
            ("@UserId", userId));
        await command.ExecuteNonQueryAsync();
    }

    public async Task<FailedLoginResult?> RecordFailedLoginAsync(int userId)
    {
        await using var connection = await _database.OpenAsync();
        await using var command = Database.Command(connection, null, """
            UPDATE dbo.Users
            SET FailedLoginAttempts = FailedLoginAttempts + 1,
                IsSuspended = CASE
                    WHEN FailedLoginAttempts + 1 >= @MaxAttempts THEN 1
                    ELSE IsSuspended
                END
            OUTPUT INSERTED.FailedLoginAttempts, INSERTED.IsSuspended
            WHERE UserId = @UserId AND IsSuspended = 0
            """,
            ("@UserId", userId),
            ("@MaxAttempts", MaxFailedLoginAttempts));

        await using var reader = await command.ExecuteReaderAsync();
        return await reader.ReadAsync()
            ? new FailedLoginResult(reader.GetInt32(0), reader.GetBoolean(1))
            : null;
    }

    public async Task<bool> SetPasswordAsync(int userId, string expectedPasswordHash, string newPasswordHash)
    {
        await using var connection = await _database.OpenAsync();
        await using var command = Database.Command(connection, null, """
            UPDATE dbo.Users
            SET PasswordHash = @NewPasswordHash
            WHERE UserId = @UserId AND PasswordHash = @ExpectedPasswordHash AND IsSuspended = 0
            """,
            ("@UserId", userId),
            ("@ExpectedPasswordHash", expectedPasswordHash),
            ("@NewPasswordHash", newPasswordHash));
        return await command.ExecuteNonQueryAsync() == 1;
    }

    /// <summary>
    /// Marks the account verified and records the sign-in. If it was never verified, its password is removed:
    /// someone else may have typed it, and Google has just shown that the email isn't theirs.
    /// Returns null when no account has this email.
    /// </summary>
    private async Task<int?> MarkGoogleSignInAsync(string email)
    {
        await using var connection = await _database.OpenAsync();
        await using var command = Database.Command(connection, null, """
            UPDATE dbo.Users
            SET PasswordHash    = CASE WHEN EmailVerifiedAt IS NULL THEN @NoPassword ELSE PasswordHash END,
                EmailVerifiedAt = COALESCE(EmailVerifiedAt, SYSUTCDATETIME()),
                LastLoginAt     = SYSUTCDATETIME(),
                FailedLoginAttempts = 0
            OUTPUT INSERTED.UserId
            WHERE Email = @Email AND IsSuspended = 0
            """,
            ("@Email", email), ("@NoPassword", NoPassword));
        return await command.ExecuteScalarAsync() is int userId ? userId : null;
    }
}

public sealed record FailedLoginResult(int Attempts, bool IsBlocked);

public sealed class AccountSuspendedException : Exception
{
    public AccountSuspendedException()
        : base("This account has been suspended.")
    {
    }
}
