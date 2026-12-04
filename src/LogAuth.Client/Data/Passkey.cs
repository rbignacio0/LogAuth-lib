using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace LogAuth.Client.Data;

/// <summary>
/// Represents a 6-digit passkey for email-based authentication.
/// Passkeys are single-use, short-lived codes generated during registration or login.
/// </summary>
[Table("passkeys")]
public class Passkey
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; }

    [Required]
    [Column("user_id")]
    public Guid UserId { get; set; }

    [Required]
    [Column("code")]
    [MaxLength(6)]
    public string Code { get; set; } = string.Empty;

    [Column("expires_at")]
    public DateTimeOffset ExpiresAt { get; set; }

    [Column("used")]
    public bool Used { get; set; }

    [Column("created_at")]
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>
    /// The user this passkey belongs to.
    /// </summary>
    [ForeignKey(nameof(UserId))]
    public User User { get; set; } = null!;

    /// <summary>
    /// Indicates whether the passkey is still valid (not expired, not used).
    /// </summary>
    public bool IsValid => !Used && ExpiresAt > DateTimeOffset.UtcNow;
}