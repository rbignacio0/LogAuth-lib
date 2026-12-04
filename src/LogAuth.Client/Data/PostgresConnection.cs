namespace LogAuth.Client.Data;

/// <summary>
/// Builds a PostgreSQL connection string from environment variables.
/// Never hardcodes database credentials per security policy.
/// </summary>
public static class PostgresConnection
{
    /// <summary>
    /// Gets the PostgreSQL connection string from environment variables.
    /// </summary>
    /// <returns>A Npgsql connection string.</returns>
    public static string GetConnectionString()
    {
        var host = Environment.GetEnvironmentVariable("DB_HOST") ?? "localhost";
        var port = Environment.GetEnvironmentVariable("DB_PORT") ?? "5433";
        var database = Environment.GetEnvironmentVariable("DB_NAME") ?? "uuid-ossp";
        var username = Environment.GetEnvironmentVariable("DB_USER") ?? "postgres";
        var password = Environment.GetEnvironmentVariable("DB_PASSWORD") ?? string.Empty;

        if (string.IsNullOrEmpty(password))
        {
            throw new InvalidOperationException(
                "DB_PASSWORD environment variable must be set. " +
                "Never hardcode database credentials.");
        }

        return new Npgsql.NpgsqlConnectionStringBuilder
        {
            Host = host,
            Port = int.Parse(port, System.Globalization.CultureInfo.InvariantCulture),
            Database = database,
            Username = username,
            Password = password,
            Pooling = true
        }.ConnectionString;
    }
}
