using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace LogAuth.Client.Data;

/// <summary>
/// Design-time factory for AuthDbContext to enable EF Core migrations.
/// </summary>
public class AuthDbContextFactory : IDesignTimeDbContextFactory<AuthDbContext>
{
    /// <inheritdoc/>
    public AuthDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<AuthDbContext>();
        optionsBuilder.UseNpgsql(PostgresConnection.GetConnectionString());
        return new AuthDbContext(optionsBuilder.Options);
    }
}