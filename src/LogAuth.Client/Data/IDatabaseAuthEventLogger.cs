namespace LogAuth.Client.Data;

public interface IDatabaseAuthEventLogger
{
    Task WriteAuditAsync(
        string eventType,
        string outcome,
        Guid? userId,
        CancellationToken cancellationToken = default);

    Task WriteErrorAsync(
        string operation,
        Guid? userId,
        Exception exception,
        CancellationToken cancellationToken = default);
}
