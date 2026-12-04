using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace LogAuth.Client.Data;

[Table("auth_audit_logs")]
public sealed class AuthAuditLog
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; }

    [Column("user_id")]
    public Guid? UserId { get; set; }

    [Required]
    [MaxLength(100)]
    [Column("event_type")]
    public string EventType { get; set; } = string.Empty;

    [Required]
    [MaxLength(20)]
    [Column("outcome")]
    public string Outcome { get; set; } = string.Empty;

    [Column("occurred_at")]
    public DateTimeOffset OccurredAt { get; set; }
}
