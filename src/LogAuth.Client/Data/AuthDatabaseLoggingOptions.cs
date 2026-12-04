using System.ComponentModel.DataAnnotations;

namespace LogAuth.Client.Data;

public sealed class AuthDatabaseLoggingOptions
{
    public bool AuditEnabled { get; set; }

    public bool ErrorEnabled { get; set; }

    [Range(30, 36500)]
    public int RetentionDays { get; set; } = 30;
}
