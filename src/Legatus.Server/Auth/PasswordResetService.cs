using System.Security.Cryptography;
using Legatus.Server.Data;
using Microsoft.Data.SqlClient;

namespace Legatus.Server.Auth;

public enum PasswordResetResult { Completed, InvalidCode }

public sealed class PasswordResetService
{
    private const int MaxAttempts = 5;
    private const int ResendSeconds = 30;

    private readonly Database _database;
    private readonly PasswordHasher _hasher;
    private readonly IEmailSender _email;
    private readonly ILogger<PasswordResetService> _logger;

    public PasswordResetService(
        Database database,
        PasswordHasher hasher,
        IEmailSender email,
        ILogger<PasswordResetService> logger)
    {
        _database = database;
        _hasher = hasher;
        _email = email;
        _logger = logger;
    }

    public async Task SendCodeAsync(int userId, string email, CancellationToken cancellationToken)
    {
        string code = RandomNumberGenerator.GetInt32(1_000_000).ToString("D6");
        string codeHash = _hasher.Hash(code);
        await using SqlConnection connection = await _database.OpenAsync(cancellationToken);
        await using (var save = Database.Command(connection, null,
            "EXEC dbo.usp_SavePasswordResetCode @UserId, @CodeHash, @ResendSeconds",
            ("@UserId", userId),
            ("@CodeHash", codeHash),
            ("@ResendSeconds", ResendSeconds)))
        {
            if (!Convert.ToBoolean(await save.ExecuteScalarAsync(cancellationToken)))
            {
                return;
            }
        }

        try
        {
            await _email.SendAsync(
                email,
                "Reset your Legatus password",
                $"Your Legatus password reset code is {code}.\n\nIt expires in 10 minutes. If you didn't request this, you can ignore this email.",
                cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not send a password reset code");
            await using var remove = Database.Command(connection, null,
                "DELETE FROM dbo.PasswordResetCodes WHERE UserId = @UserId AND CodeHash = @CodeHash",
                ("@UserId", userId),
                ("@CodeHash", codeHash));
            await remove.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    public async Task<PasswordResetResult> ResetPasswordAsync(
        int userId,
        string code,
        string newPasswordHash,
        CancellationToken cancellationToken)
    {
        await using SqlConnection connection = await _database.OpenAsync(cancellationToken);
        await using SqlTransaction transaction =
            (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);

        string? codeHash;
        await using (var take = Database.Command(connection, transaction, """
            UPDATE dbo.PasswordResetCodes WITH (UPDLOCK, ROWLOCK)
            SET Attempts = Attempts + 1
            OUTPUT INSERTED.CodeHash
            WHERE UserId = @UserId
              AND ExpiresAt > SYSUTCDATETIME()
              AND Attempts < @MaxAttempts
            """,
            ("@UserId", userId),
            ("@MaxAttempts", MaxAttempts)))
        {
            codeHash = await take.ExecuteScalarAsync(cancellationToken) as string;
        }

        if (codeHash is null)
        {
            await transaction.CommitAsync(cancellationToken);
            return PasswordResetResult.InvalidCode;
        }

        if (!_hasher.Verify(code, codeHash))
        {
            await transaction.CommitAsync(cancellationToken);
            return PasswordResetResult.InvalidCode;
        }

        await using (var update = Database.Command(connection, transaction, """
            UPDATE dbo.Users
            SET PasswordHash = @PasswordHash
            WHERE UserId = @UserId AND EmailVerifiedAt IS NOT NULL AND IsSuspended = 0
            """,
            ("@PasswordHash", newPasswordHash),
            ("@UserId", userId)))
        {
            if (await update.ExecuteNonQueryAsync(cancellationToken) != 1)
            {
                await transaction.CommitAsync(cancellationToken);
                return PasswordResetResult.InvalidCode;
            }
        }

        await using (var remove = Database.Command(connection, transaction,
            "DELETE FROM dbo.PasswordResetCodes WHERE UserId = @UserId",
            ("@UserId", userId)))
        {
            await remove.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return PasswordResetResult.Completed;
    }
}
