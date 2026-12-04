using Microsoft.Extensions.Options;

namespace LogAuth.Client.Data;

public sealed class DatabaseAuthEventLogger : IDatabaseAuthEventLogger
{
    private readonly AuthDbContext _dbContext;
    private readonly IOptionsMonitor<AuthDatabaseLoggingOptions> _options;

    public DatabaseAuthEventLogger(
        AuthDbContext dbContext,
        IOptionsMonitor<AuthDatabaseLoggingOptions> options)
    {
        _dbContext = dbContext;
        _options = options;
    }

    public async Task WriteAuditAsync(
        string eventType,
        string outcome,
        Guid? userId,
        CancellationToken cancellationToken = default)
    {
        if (!_options.CurrentValue.AuditEnabled)
        {
            return;
        }

        _dbContext.AuditLogs.Add(new AuthAuditLog
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            EventType = eventType,
            Outcome = outcome,
            OccurredAt = DateTimeOffset.UtcNow
        });
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task WriteErrorAsync(
        string operation,
        Guid? userId,
        Exception exception,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(exception);
        if (!_options.CurrentValue.ErrorEnabled)
        {
            return;
        }

        _dbContext.ErrorLogs.Add(new AuthErrorLog
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Operation = operation,
            ExceptionType = exception.GetType().Name,
            OccurredAt = DateTimeOffset.UtcNow
        });
        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}
