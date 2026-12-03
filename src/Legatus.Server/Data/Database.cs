using Microsoft.Data.SqlClient;

namespace Legatus.Server.Data;

/// <summary>
/// Opens connections to SQL Server and builds parameterised commands.
/// Every query in the app goes through here, so there is one place to look.
/// </summary>
public sealed class Database
{
    private readonly string _connectionString;

    public Database(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("Legatus")
            ?? throw new InvalidOperationException(
                "The connection string 'Legatus' is missing from appsettings.json.");
    }

    public async Task<SqlConnection> OpenAsync(CancellationToken cancellationToken = default)
    {
        var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }

    /// <summary>
    /// Creates a command with named parameters. A null value is sent as SQL NULL.
    /// Example: Database.Command(connection, null, "SELECT ... WHERE UserId = @UserId", ("@UserId", 5))
    /// </summary>
    public static SqlCommand Command(
        SqlConnection connection,
        SqlTransaction? transaction,
        string sql,
        params (string Name, object? Value)[] parameters)
    {
        var command = new SqlCommand(sql, connection, transaction);
        foreach (var (name, value) in parameters)
        {
            SqlParameter parameter = command.Parameters.AddWithValue(name, value ?? DBNull.Value);

            // By default a DateTime is sent as the old DATETIME type, which rounds milliseconds.
            if (value is DateTime)
            {
                parameter.SqlDbType = System.Data.SqlDbType.DateTime2;
            }
        }
        return command;
    }
}
