using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace LogAuth.Client.Data;

/// <summary>
/// Represents a linked OAuth account (Google or Facebook) for a user.
/// </summary>
[Table("oauth_accounts")]
public class OAuthAccount
{
    [Key]
    [Column("id")]
    public Guid Id { get; set; }

    [Required]
    [Column("user_id")]
    public Guid UserId { get; set; }

    [Required]
    [Column("provider")]
    [MaxLength(50)]
    public string Provider { get; set; } = string.Empty; // 'google' or 'facebook'

    [Required]
    [Column("provider_account_id")]
    [MaxLength(255)]
    public string ProviderAccountId { get; set; } = string.Empty;

    [Column("created_at")]
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>
    /// The user this OAuth account belongs to.
    /// </summary>
    [ForeignKey(nameof(UserId))]
    public User User { get; set; } = null!;
}