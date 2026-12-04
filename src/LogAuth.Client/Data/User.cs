using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace LogAuth.Client.Data;

/// <summary>
/// Represents a user in the SSO system. Email is the primary unique identifier.
/// </summary>
[Table("users")]
public class User
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; }

    [Required]
    [Column("email")]
    [MaxLength(255)]
    public string Email { get; set; } = string.Empty;

    [Column("full_name")]
    [MaxLength(255)]
    public string? FullName { get; set; }

    [Column("avatar_url")]
    public string? AvatarUrl { get; set; }

    [Column("email_verified")]
    public bool EmailVerified { get; set; }

    [Column("role")]
    [MaxLength(50)]
    public string Role { get; set; } = "user";

    [Column("created_at")]
    public DateTimeOffset CreatedAt { get; set; }

    [Column("email_verification_token")]
    [MaxLength(255)]
    public string? EmailVerificationToken { get; set; }

    [Column("email_verification_token_expires_at")]
    public DateTimeOffset? EmailVerificationTokenExpiresAt { get; set; }

    /// <summary>
    /// Linked OAuth accounts for this user.
    /// </summary>
    public ICollection<OAuthAccount> OAuthAccounts { get; set; } = new List<OAuthAccount>();

    /// <summary>
    /// Active sessions for this user.
    /// </summary>
    public ICollection<Session> Sessions { get; set; } = new List<Session>();
}