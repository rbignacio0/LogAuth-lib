using LogAuth.Client.Data;
using Npgsql;
using Xunit;

namespace LogAuth.Client.Tests;

public class PostgresConnectionTests
{
    [Fact]
    public void GetConnectionString_UsesConfiguredEnvironmentVariables()
    {
        var originalValues = new Dictionary<string, string?>
        {
            ["DB_HOST"] = Environment.GetEnvironmentVariable("DB_HOST"),
            ["DB_PORT"] = Environment.GetEnvironmentVariable("DB_PORT"),
            ["DB_NAME"] = Environment.GetEnvironmentVariable("DB_NAME"),
            ["DB_USER"] = Environment.GetEnvironmentVariable("DB_USER"),
            ["DB_PASSWORD"] = Environment.GetEnvironmentVariable("DB_PASSWORD")
        };

        try
        {
            Environment.SetEnvironmentVariable("DB_HOST", "db.example.test");
            Environment.SetEnvironmentVariable("DB_PORT", "6543");
            Environment.SetEnvironmentVariable("DB_NAME", "auth_test");
            Environment.SetEnvironmentVariable("DB_USER", "auth_user");
            Environment.SetEnvironmentVariable("DB_PASSWORD", "test-only-password");

            var connectionString = new NpgsqlConnectionStringBuilder(PostgresConnection.GetConnectionString());

            Assert.Equal("db.example.test", connectionString.Host);
            Assert.Equal(6543, connectionString.Port);
            Assert.Equal("auth_test", connectionString.Database);
            Assert.Equal("auth_user", connectionString.Username);
            Assert.Equal("test-only-password", connectionString.Password);
        }
        finally
        {
            foreach (var (name, value) in originalValues)
            {
                Environment.SetEnvironmentVariable(name, value);
            }
        }
    }
}
