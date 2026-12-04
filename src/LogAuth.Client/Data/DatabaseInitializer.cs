using Npgsql;

namespace LogAuth.Client.Data;

/// <summary>
/// Initializes the PostgreSQL database: creates the database if it doesn't exist
/// and enables the uuid-ossp extension for UUID generation.
/// </summary>
public static class DatabaseInitializer
{
    /// <summary>
    /// Ensures the target database exists and the uuid-ossp extension is enabled.
    /// Connects to the default 'postgres' database to create the target database.
    /// </summary>
    public static async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        var connectionString = PostgresConnection.GetConnectionString();

        // Parse the database name from the connection string
        var databaseName = ExtractDatabaseName(connectionString);

        // Connect to the default 'postgres' database to create our target database
        var adminConnectionString = BuildAdminConnectionString(connectionString);

        await using var adminConn = new NpgsqlConnection(adminConnectionString);
        await adminConn.OpenAsync(cancellationToken);

        // Check if the database exists
        var checkDbCmd = new NpgsqlCommand(
            "SELECT 1 FROM pg_database WHERE datname = @dbname",
            adminConn);
        checkDbCmd.Parameters.AddWithValue("@dbname", databaseName);

        var dbExists = await checkDbCmd.ExecuteScalarAsync(cancellationToken) != null;

        if (!dbExists)
        {
            // Create the database (cannot run CREATE DATABASE inside a transaction)
            var createDbCmd = new NpgsqlCommand(
                $"CREATE DATABASE \"{databaseName}\"",
                adminConn);
            await createDbCmd.ExecuteNonQueryAsync(cancellationToken);
        }

        await adminConn.CloseAsync();

        // Now connect to the target database and enable the uuid-ossp extension
        await using var targetConn = new NpgsqlConnection(connectionString);
        await targetConn.OpenAsync(cancellationToken);

        var enableExtCmd = new NpgsqlCommand(
            "CREATE EXTENSION IF NOT EXISTS \"uuid-ossp\"",
            targetConn);
        await enableExtCmd.ExecuteNonQueryAsync(cancellationToken);

        await targetConn.CloseAsync();
    }

    private static string ExtractDatabaseName(string connectionString)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        return builder.Database ?? "uuid-ossp";
    }

    private static string BuildAdminConnectionString(string connectionString)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        builder.Database = "postgres";
        return builder.ConnectionString;
    }
}