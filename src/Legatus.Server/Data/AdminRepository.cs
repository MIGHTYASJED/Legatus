using Microsoft.Data.SqlClient;

namespace Legatus.Server.Data;

public sealed record AdminSummary(int Users, int ActiveUsers, int SuspendedUsers, int SignupsToday, int AiRequestsToday);

public sealed record AdminUserRow(
    int UserId,
    string Email,
    string FullName,
    string Plan,
    bool IsSuspended,
    DateTime CreatedAt,
    DateTime? LastLoginAt,
    int UsedToday,
    int DailyLimit);

public sealed record BlockedUserRow(int UserId, string Email, string FullName, int FailedLoginAttempts);

public sealed record AdminUsageRow(
    string Email,
    string Provider,
    string Model,
    string Tier,
    bool Succeeded,
    int DurationMs,
    DateTime CalledAt);

public sealed record AdminAuditRow(
    long AuditId,
    string ActorEmail,
    string? TargetEmail,
    string Action,
    string? Details,
    DateTime CreatedAt);

public sealed class AdminRepository
{
    private readonly Database _database;

    public AdminRepository(Database database)
    {
        _database = database;
    }

    public async Task<AdminSummary> GetSummaryAsync(CancellationToken cancellationToken = default)
    {
        await using SqlConnection connection = await _database.OpenAsync(cancellationToken);
        await using var command = Database.Command(connection, null, """
            SELECT
                (SELECT COUNT(*) FROM dbo.Users) AS Users,
                (SELECT COUNT(*) FROM dbo.Users WHERE IsSuspended = 0) AS ActiveUsers,
                (SELECT COUNT(*) FROM dbo.Users WHERE IsSuspended = 1) AS SuspendedUsers,
                (SELECT COUNT(*) FROM dbo.Users
                 WHERE CreatedAt >= CONVERT(DATE, SYSUTCDATETIME())) AS SignupsToday,
                (SELECT COALESCE(SUM(RequestCount), 0) FROM dbo.UserDailyUsage
                 WHERE UsageDate = CONVERT(DATE, SYSUTCDATETIME())) AS AiRequestsToday
            """);

        await using SqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            throw new InvalidOperationException("The admin summary query returned no result.");
        }

        return new AdminSummary(
            reader.GetInt32(0),
            reader.GetInt32(1),
            reader.GetInt32(2),
            reader.GetInt32(3),
            reader.GetInt32(4));
    }

    public async Task<IReadOnlyList<AdminUserRow>> FindUsersAsync(
        string search, int take = 200, CancellationToken cancellationToken = default)
    {
        await using SqlConnection connection = await _database.OpenAsync(cancellationToken);
        await using var command = Database.Command(connection, null, """
            SELECT TOP (@Take)
                u.UserId, u.Email, u.FullName, u.PlanName, u.IsSuspended, u.CreatedAt, u.LastLoginAt,
                COALESCE(d.RequestCount, 0) AS UsedToday
            FROM dbo.Users AS u
            LEFT JOIN dbo.UserDailyUsage AS d
              ON d.UserId = u.UserId AND d.UsageDate = CONVERT(DATE, SYSUTCDATETIME())
            WHERE @Search = N'' OR u.Email LIKE @Search OR u.FullName LIKE @Search
            ORDER BY u.CreatedAt DESC, u.UserId DESC
            """,
            ("@Take", take), ("@Search", search.Length == 0 ? "" : $"%{search}%"));

        var users = new List<AdminUserRow>();
        await using SqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            PlanDefinition plan = PlanUsageService.GetDefinition(reader.GetString(3));
            users.Add(new AdminUserRow(
                reader.GetInt32(0),
                reader.GetString(1),
                reader.GetString(2),
                plan.Name,
                reader.GetBoolean(4),
                reader.GetDateTime(5),
                reader.IsDBNull(6) ? null : reader.GetDateTime(6),
                reader.GetInt32(7),
                plan.DailyAiLimit));
        }

        return users;
    }

    public async Task<IReadOnlyList<BlockedUserRow>> GetBlockedUsersAsync(CancellationToken cancellationToken = default)
    {
        await using SqlConnection connection = await _database.OpenAsync(cancellationToken);
        await using var command = Database.Command(connection, null, """
            SELECT UserId, Email, FullName, FailedLoginAttempts
            FROM dbo.Users
            WHERE IsSuspended = 1 AND FailedLoginAttempts >= @MaxAttempts
            ORDER BY UserId DESC
            """,
            ("@MaxAttempts", UserRepository.MaxFailedLoginAttempts));

        var users = new List<BlockedUserRow>();
        await using SqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            users.Add(new BlockedUserRow(
                reader.GetInt32(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetInt32(3)));
        }

        return users;
    }

    public async Task<bool> ReviewLoginLockoutAsync(
        int actorUserId, int targetUserId, bool approved, CancellationToken cancellationToken = default)
    {
        await using SqlConnection connection = await _database.OpenAsync(cancellationToken);
        await using SqlTransaction transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);
        await using var command = Database.Command(connection, transaction, """
            IF NOT EXISTS
            (
                SELECT 1 FROM dbo.Users WITH (UPDLOCK, SERIALIZABLE)
                WHERE UserId = @UserId AND IsSuspended = 1 AND FailedLoginAttempts >= @MaxAttempts
            )
                RETURN;

            IF @Approved = 1
                UPDATE dbo.Users
                SET IsSuspended = 0, FailedLoginAttempts = 0
                WHERE UserId = @UserId;

            INSERT INTO dbo.AdminAuditLog (ActorUserId, TargetUserId, Action, Details)
            VALUES (@ActorUserId, @UserId,
                    CASE WHEN @Approved = 1 THEN N'login_lockout_approved' ELSE N'login_lockout_kept' END,
                    NULL);
            SELECT 1;
            """,
            ("@UserId", targetUserId),
            ("@MaxAttempts", UserRepository.MaxFailedLoginAttempts),
            ("@Approved", approved),
            ("@ActorUserId", actorUserId));
        bool reviewed = await command.ExecuteScalarAsync(cancellationToken) is int result && result == 1;
        await transaction.CommitAsync(cancellationToken);
        return reviewed;
    }

    public async Task<bool> SetPlanAsync(
        int actorUserId, int targetUserId, string planName, CancellationToken cancellationToken = default)
    {
        PlanDefinition plan = PlanUsageService.GetDefinition(planName);
        await using SqlConnection connection = await _database.OpenAsync(cancellationToken);
        await using SqlTransaction transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);

        await using var command = Database.Command(connection, transaction, """
            DECLARE @OldPlan NVARCHAR(20);
            SELECT @OldPlan = PlanName FROM dbo.Users WHERE UserId = @UserId;
            IF @OldPlan IS NULL RETURN;

            UPDATE dbo.Users SET PlanName = @PlanName WHERE UserId = @UserId;
            INSERT INTO dbo.AdminAuditLog (ActorUserId, TargetUserId, Action, Details)
            VALUES (@ActorUserId, @UserId, N'plan_changed', CONCAT(@OldPlan, N' -> ', @PlanName));
            """,
            ("@UserId", targetUserId),
            ("@PlanName", plan.Name),
            ("@ActorUserId", actorUserId));
        await command.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await UserExistsAsync(targetUserId, cancellationToken);
    }

    public async Task<bool> SetSuspendedAsync(
        int actorUserId, int targetUserId, bool suspended, CancellationToken cancellationToken = default)
    {
        await using SqlConnection connection = await _database.OpenAsync(cancellationToken);
        await using SqlTransaction transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);

        await using var command = Database.Command(connection, transaction, """
            UPDATE dbo.Users
            SET IsSuspended = @Suspended,
                FailedLoginAttempts = CASE WHEN @Suspended = 0 THEN 0 ELSE FailedLoginAttempts END
            WHERE UserId = @UserId;
            IF @@ROWCOUNT = 0 RETURN;

            INSERT INTO dbo.AdminAuditLog (ActorUserId, TargetUserId, Action, Details)
            VALUES (@ActorUserId, @UserId,
                    CASE WHEN @Suspended = 1 THEN N'user_suspended' ELSE N'user_reactivated' END,
                    NULL);
            """,
            ("@UserId", targetUserId),
            ("@Suspended", suspended),
            ("@ActorUserId", actorUserId));
        await command.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await UserExistsAsync(targetUserId, cancellationToken);
    }

    public async Task<IReadOnlyList<AdminUsageRow>> GetUsageAsync(
        int days, int take = 200, CancellationToken cancellationToken = default)
    {
        await using SqlConnection connection = await _database.OpenAsync(cancellationToken);
        await using var command = Database.Command(connection, null, """
            SELECT TOP (@Take) u.Email, a.Provider, a.ModelName, a.Tier, a.Succeeded, a.DurationMs, a.CalledAt
            FROM dbo.AiCalls AS a
            JOIN dbo.Users AS u ON u.UserId = a.UserId
            WHERE a.CalledAt >= DATEADD(DAY, -@Days, SYSUTCDATETIME())
            ORDER BY a.CalledAt DESC, a.AiCallId DESC
            """,
            ("@Take", take), ("@Days", days));

        var rows = new List<AdminUsageRow>();
        await using SqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            rows.Add(new AdminUsageRow(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetBoolean(4),
                reader.GetInt32(5),
                reader.GetDateTime(6)));
        }

        return rows;
    }

    public async Task<IReadOnlyList<AdminAuditRow>> GetAuditAsync(int take = 100, CancellationToken cancellationToken = default)
    {
        await using SqlConnection connection = await _database.OpenAsync(cancellationToken);
        await using var command = Database.Command(connection, null, """
            SELECT TOP (@Take) a.AuditId, actor.Email, target.Email, a.Action, a.Details, a.CreatedAt
            FROM dbo.AdminAuditLog AS a
            JOIN dbo.Users AS actor ON actor.UserId = a.ActorUserId
            LEFT JOIN dbo.Users AS target ON target.UserId = a.TargetUserId
            ORDER BY a.CreatedAt DESC, a.AuditId DESC
            """, ("@Take", take));

        var rows = new List<AdminAuditRow>();
        await using SqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            rows.Add(new AdminAuditRow(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetString(4),
                reader.GetDateTime(5)));
        }

        return rows;
    }

    private async Task<bool> UserExistsAsync(int userId, CancellationToken cancellationToken)
    {
        await using SqlConnection connection = await _database.OpenAsync(cancellationToken);
        await using var command = Database.Command(connection, null,
            "SELECT COUNT(*) FROM dbo.Users WHERE UserId = @UserId", ("@UserId", userId));
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken)) == 1;
    }
}
