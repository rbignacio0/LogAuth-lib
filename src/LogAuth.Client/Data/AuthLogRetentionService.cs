using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LogAuth.Client.Data;

internal sealed class AuthLogRetentionService : BackgroundService
{
    private static readonly TimeSpan CleanupInterval = TimeSpan.FromHours(24);
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptionsMonitor<AuthDatabaseLoggingOptions> _options;
    private readonly ILogger<AuthLogRetentionService> _logger;

    public AuthLogRetentionService(
        IServiceScopeFactory scopeFactory,
        IOptionsMonitor<AuthDatabaseLoggingOptions> options,
        ILogger<AuthLogRetentionService> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(CleanupInterval);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await DeleteExpiredLogsAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Database authentication log retention cleanup failed.");
            }

            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken))
                {
                    break;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task DeleteExpiredLogsAsync(CancellationToken cancellationToken)
    {
        var retentionDays = _options.CurrentValue.RetentionDays;
        if (retentionDays < 30)
        {
            throw new InvalidOperationException("Database log retention must be at least 30 days.");
        }

        var cutoff = DateTimeOffset.UtcNow.AddDays(-retentionDays);
        await using var scope = _scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        await dbContext.AuditLogs
            .Where(log => log.OccurredAt < cutoff)
            .ExecuteDeleteAsync(cancellationToken);
        await dbContext.ErrorLogs
            .Where(log => log.OccurredAt < cutoff)
            .ExecuteDeleteAsync(cancellationToken);
    }
}
