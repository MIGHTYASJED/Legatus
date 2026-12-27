using System.Security.Cryptography;
using Legatus.Server.Data;

namespace Legatus.Server.Auth;

public enum SendCodeResult { Sent, TooSoon, Failed }

public enum CheckCodeResult { Correct, Wrong, Expired }

/// <summary>
/// The 6-digit code that proves a new user owns their email address.
/// A code lasts 10 minutes and allows 5 tries. A new one can be sent every 30 seconds.
/// Only a hash of the code is stored (same PBKDF2 hashing as passwords).
/// </summary>
public sealed class EmailVerification
{
    private const int MaxAttempts = 5;
    private const int ResendSeconds = 30;

    private readonly Database _database;
    private readonly PasswordHasher _hasher;
    private readonly IEmailSender _email;
    private readonly ILogger<EmailVerification> _logger;

    public EmailVerification(Database database, PasswordHasher hasher, IEmailSender email, ILogger<EmailVerification> logger)
    {
        _database = database;
        _hasher = hasher;
        _email = email;
        _logger = logger;
    }

    public async Task<SendCodeResult> SendCodeAsync(int userId, string email)
    {
        await using var connection = await _database.OpenAsync();

        // Store the code first. The procedure refuses if the last code is under 30 s old, in the
        // same step, so a double-click can't send two different codes.
        string code = RandomNumberGenerator.GetInt32(1_000_000).ToString("D6");
        string codeHash = _hasher.Hash(code);
        await using (var save = Database.Command(connection, null,
            "EXEC dbo.usp_SaveEmailCode @UserId, @CodeHash, @ResendSeconds",
            ("@UserId", userId), ("@CodeHash", codeHash), ("@ResendSeconds", ResendSeconds)))
        {
            if (!Convert.ToBoolean(await save.ExecuteScalarAsync()))
            {
                return SendCodeResult.TooSoon;
            }
        }

        try
        {
            await _email.SendAsync(email, $"Your Legatus code is {code}",
                $"Your Legatus verification code is {code}.\n\nIt expires in 10 minutes. If you didn't sign up, you can ignore this email.");
            return SendCodeResult.Sent;
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Could not send the code to {Email}: {Message}", email, ex.Message);

            // Nobody received this code, so remove it: the user may try again straight away.
            await using var remove = Database.Command(connection, null,
                "DELETE FROM dbo.EmailCodes WHERE UserId = @UserId AND CodeHash = @CodeHash",
                ("@UserId", userId), ("@CodeHash", codeHash));
            await remove.ExecuteNonQueryAsync();
            return SendCodeResult.Failed;
        }
    }

    /// <summary>Checks the code. When it is correct, the user is marked verified and the code is removed.</summary>
    public async Task<CheckCodeResult> CheckCodeAsync(int userId, string code)
    {
        await using var connection = await _database.OpenAsync();

        // Count the try BEFORE checking it, in one statement, so parallel requests can't
        // get more than 5 guesses between them.
        string codeHash;
        await using (var take = Database.Command(connection, null,
            "UPDATE dbo.EmailCodes SET Attempts = Attempts + 1 OUTPUT INSERTED.CodeHash " +
            "WHERE UserId = @UserId AND ExpiresAt > SYSUTCDATETIME() AND Attempts < @MaxAttempts",
            ("@UserId", userId), ("@MaxAttempts", MaxAttempts)))
        {
            if (await take.ExecuteScalarAsync() is not string stored)
            {
                return CheckCodeResult.Expired;
            }
            codeHash = stored;
        }

        if (!_hasher.Verify(code, codeHash))
        {
            return CheckCodeResult.Wrong;
        }

        await using var done = Database.Command(connection, null, """
            UPDATE dbo.Users SET EmailVerifiedAt = SYSUTCDATETIME() WHERE UserId = @UserId;
            DELETE FROM dbo.EmailCodes WHERE UserId = @UserId;
            """, ("@UserId", userId));
        await done.ExecuteNonQueryAsync();
        return CheckCodeResult.Correct;
    }
}
