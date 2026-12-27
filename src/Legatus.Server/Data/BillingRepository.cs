using Microsoft.Data.SqlClient;

namespace Legatus.Server.Data;

public sealed record BillingRequestRow(
    long RequestId,
    string PlanName,
    string Status,
    string? TransactionReference,
    string? AdminNote,
    DateTime CreatedAt,
    DateTime? ReviewedAt);

public sealed record AdminBillingRequestRow(
    long RequestId,
    int UserId,
    string Email,
    string FullName,
    string PlanName,
    string? TransactionReference,
    DateTime CreatedAt);

public sealed record BillingEvidence(byte[] Content, string ContentType);

public sealed class BillingRepository
{
    private readonly Database _database;

    public BillingRepository(Database database)
    {
        _database = database;
    }

    public async Task<IReadOnlyList<BillingRequestRow>> GetUserRequestsAsync(
        int userId, CancellationToken cancellationToken = default)
    {
        await using SqlConnection connection = await _database.OpenAsync(cancellationToken);
        await using var command = Database.Command(connection, null, """
            SELECT BillingRequestId, PlanName, Status, TransactionReference, AdminNote, CreatedAt, ReviewedAt
            FROM dbo.BillingRequests
            WHERE UserId = @UserId
            ORDER BY CreatedAt DESC, BillingRequestId DESC
            """, ("@UserId", userId));

        var rows = new List<BillingRequestRow>();
        await using SqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            rows.Add(new BillingRequestRow(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetString(4),
                reader.GetDateTime(5),
                reader.IsDBNull(6) ? null : reader.GetDateTime(6)));
        }

        return rows;
    }

    public async Task<long?> CreateRequestAsync(
        int userId,
        string planName,
        string? transactionReference,
        byte[] evidence,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        await using SqlConnection connection = await _database.OpenAsync(cancellationToken);
        await using var command = Database.Command(connection, null, """
            INSERT INTO dbo.BillingRequests
                (UserId, PlanName, TransactionReference, Evidence, EvidenceContentType)
            OUTPUT INSERTED.BillingRequestId
            VALUES
                (@UserId, @PlanName, @TransactionReference, @Evidence, @ContentType)
            """,
            ("@UserId", userId),
            ("@PlanName", planName),
            ("@TransactionReference", transactionReference),
            ("@Evidence", evidence),
            ("@ContentType", contentType));
        command.Parameters["@Evidence"].SqlDbType = System.Data.SqlDbType.VarBinary;
        command.Parameters["@Evidence"].Size = -1;

        try
        {
            return await command.ExecuteScalarAsync(cancellationToken) is long requestId ? requestId : null;
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            return null;
        }
    }

    public async Task<IReadOnlyList<AdminBillingRequestRow>> GetPendingRequestsAsync(
        CancellationToken cancellationToken = default)
    {
        await using SqlConnection connection = await _database.OpenAsync(cancellationToken);
        await using var command = Database.Command(connection, null, """
            SELECT r.BillingRequestId, u.UserId, u.Email, u.FullName, r.PlanName,
                   r.TransactionReference, r.CreatedAt
            FROM dbo.BillingRequests AS r
            JOIN dbo.Users AS u ON u.UserId = r.UserId
            WHERE r.Status = N'Pending'
            ORDER BY r.CreatedAt ASC, r.BillingRequestId ASC
            """);

        var rows = new List<AdminBillingRequestRow>();
        await using SqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            rows.Add(new AdminBillingRequestRow(
                reader.GetInt64(0),
                reader.GetInt32(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.IsDBNull(5) ? null : reader.GetString(5),
                reader.GetDateTime(6)));
        }

        return rows;
    }

    public async Task<BillingEvidence?> GetEvidenceAsync(long requestId, CancellationToken cancellationToken = default)
    {
        await using SqlConnection connection = await _database.OpenAsync(cancellationToken);
        await using var command = Database.Command(connection, null, """
            SELECT Evidence, EvidenceContentType
            FROM dbo.BillingRequests
            WHERE BillingRequestId = @RequestId
            """, ("@RequestId", requestId));
        await using SqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken)
            ? new BillingEvidence((byte[])reader["Evidence"], reader.GetString(1))
            : null;
    }

    public async Task<bool> ReviewRequestAsync(
        int adminUserId,
        long requestId,
        bool approved,
        string? note,
        CancellationToken cancellationToken = default)
    {
        await using SqlConnection connection = await _database.OpenAsync(cancellationToken);
        await using SqlTransaction transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);
        (int UserId, string PlanName)? request = null;
        await using (var read = Database.Command(connection, transaction, """
            SELECT UserId, PlanName
            FROM dbo.BillingRequests WITH (UPDLOCK, ROWLOCK)
            WHERE BillingRequestId = @RequestId AND Status = N'Pending'
            """, ("@RequestId", requestId)))
        {
            await using SqlDataReader reader = await read.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken))
            {
                request = (reader.GetInt32(0), reader.GetString(1));
            }
        }
        if (request is not { } target)
        {
            await transaction.RollbackAsync(cancellationToken);
            return false;
        }
        int userId = target.UserId;
        string planName = target.PlanName;

        await using (var updateRequest = Database.Command(connection, transaction, """
            UPDATE dbo.BillingRequests
            SET Status = @Status, AdminUserId = @AdminUserId, AdminNote = @AdminNote,
                ReviewedAt = SYSUTCDATETIME()
            WHERE BillingRequestId = @RequestId AND Status = N'Pending'
            """,
            ("@Status", approved ? "Approved" : "Rejected"),
            ("@AdminUserId", adminUserId),
            ("@AdminNote", note),
            ("@RequestId", requestId)))
        {
            if (await updateRequest.ExecuteNonQueryAsync(cancellationToken) != 1)
            {
                await transaction.RollbackAsync(cancellationToken);
                return false;
            }
        }

        if (approved)
        {
            await using var updatePlan = Database.Command(connection, transaction,
                "UPDATE dbo.Users SET PlanName = @PlanName WHERE UserId = @UserId",
                ("@PlanName", planName),
                ("@UserId", userId));
            await updatePlan.ExecuteNonQueryAsync(cancellationToken);
        }

        await using (var audit = Database.Command(connection, transaction, """
            INSERT INTO dbo.AdminAuditLog (ActorUserId, TargetUserId, Action, Details)
            VALUES (@AdminUserId, @UserId, @Action, @Details)
            """,
            ("@AdminUserId", adminUserId),
            ("@UserId", userId),
            ("@Action", approved ? "payment_approved" : "payment_rejected"),
            ("@Details", approved ? $"Plan: {planName}" : note ?? $"Plan: {planName}")))
        {
            await audit.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return true;
    }
}
