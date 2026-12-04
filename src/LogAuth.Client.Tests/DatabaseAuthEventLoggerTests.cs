using LogAuth.Client.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace LogAuth.Client.Tests;

public class DatabaseAuthEventLoggerTests
{
    [Fact]
    public async Task WriteAuditAsync_WhenEnabled_PersistsEventWithoutEmailOrCredential()
    {
        await using var dbContext = CreateDbContext();
        var logger = CreateLogger(dbContext, new AuthDatabaseLoggingOptions { AuditEnabled = true });
        var userId = Guid.NewGuid();

        await logger.WriteAuditAsync("sign_in.passkey", "success", userId);

        var record = await dbContext.AuditLogs.SingleAsync();
        Assert.Equal(userId, record.UserId);
        Assert.Equal("sign_in.passkey", record.EventType);
        Assert.Equal("success", record.Outcome);
        Assert.DoesNotContain("email", typeof(AuthAuditLog).GetProperties().Select(property => property.Name), StringComparer.OrdinalIgnoreCase);
        Assert.DoesNotContain("passkey", typeof(AuthAuditLog).GetProperties().Select(property => property.Name), StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task WriteAuditAsync_WhenDisabled_DoesNotPersistEvent()
    {
        await using var dbContext = CreateDbContext();
        var logger = CreateLogger(dbContext, new AuthDatabaseLoggingOptions { AuditEnabled = false });

        await logger.WriteAuditAsync("sign_in.passkey", "success", Guid.NewGuid());

        Assert.Empty(await dbContext.AuditLogs.ToListAsync());
    }

    [Fact]
    public async Task WriteErrorAsync_WhenEnabled_PersistsSanitizedExceptionType()
    {
        await using var dbContext = CreateDbContext();
        var logger = CreateLogger(dbContext, new AuthDatabaseLoggingOptions { ErrorEnabled = true });

        await logger.WriteErrorAsync(
            "sign_in.passkey",
            null,
            new InvalidOperationException("Sensitive token must not be copied to the database"));

        var record = await dbContext.ErrorLogs.SingleAsync();
        Assert.Equal("sign_in.passkey", record.Operation);
        Assert.Equal(nameof(InvalidOperationException), record.ExceptionType);
        Assert.DoesNotContain("Sensitive token", string.Join(' ', typeof(AuthErrorLog).GetProperties().Select(property => property.Name)));
    }

    [Fact]
    public async Task WriteErrorAsync_WhenDisabled_DoesNotPersistEvent()
    {
        await using var dbContext = CreateDbContext();
        var logger = CreateLogger(dbContext, new AuthDatabaseLoggingOptions { ErrorEnabled = false });

        await logger.WriteErrorAsync("registration", null, new Exception("failure"));

        Assert.Empty(await dbContext.ErrorLogs.ToListAsync());
    }

    private static AuthDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<AuthDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AuthDbContext(options);
    }

    private static DatabaseAuthEventLogger CreateLogger(
        AuthDbContext dbContext,
        AuthDatabaseLoggingOptions loggingOptions)
    {
        var optionsMonitor = Mock.Of<IOptionsMonitor<AuthDatabaseLoggingOptions>>(
            monitor => monitor.CurrentValue == loggingOptions);
        return new DatabaseAuthEventLogger(dbContext, optionsMonitor);
    }
}
