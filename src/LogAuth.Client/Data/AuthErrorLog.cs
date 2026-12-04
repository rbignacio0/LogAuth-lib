using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace LogAuth.Client.Data;

[Table("auth_error_logs")]
public sealed class AuthErrorLog
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; }

    [Column("user_id")]
    public Guid? UserId { get; set; }

    [Required]
    [MaxLength(100)]
    [Column("operation")]
    public string Operation { get; set; } = string.Empty;

    [Required]
    [MaxLength(200)]
    [Column("exception_type")]
    public string ExceptionType { get; set; } = string.Empty;

    [Column("occurred_at")]
    public DateTimeOffset OccurredAt { get; set; }
}
