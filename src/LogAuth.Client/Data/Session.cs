using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace LogAuth.Client.Data;

/// <summary>
/// Represents an active session token for a user.
/// Supports instant revocation and session validation.
/// </summary>
[Table("sessions")]
public class Session
{
    [Key]
    [Column("token")]
    [MaxLength(255)]
    public string Token { get; set; } = string.Empty;

    [Required]
    [Column("user_id")]
    public Guid UserId { get; set; }

    [Column("expires_at")]
    public DateTimeOffset ExpiresAt { get; set; }

    /// <summary>
    /// The user this session belongs to.
    /// </summary>
    [ForeignKey(nameof(UserId))]
    public User User { get; set; } = null!;
}