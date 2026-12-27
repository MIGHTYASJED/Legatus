namespace Legatus.Server.Tests;

public sealed class SqlFactAttribute : FactAttribute
{
    public SqlFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("LEGATUS_TEST_SQL_CONNECTION_STRING")))
        {
            Skip = "Set LEGATUS_TEST_SQL_CONNECTION_STRING to a SQL Server connection string whose initial catalog is master.";
        }
    }
}
