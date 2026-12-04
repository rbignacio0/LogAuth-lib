namespace LogAuth.Client.Models;

/// <summary>
/// Result of a session validation operation.
/// </summary>
public class AuthResult
{
    /// <summary>
    /// Indicates whether the session is valid.
    /// </summary>
    public bool IsValid { get; set; }

    /// <summary>
    /// The authenticated user profile, if the session is valid.
    /// </summary>
    public UserProfile? User { get; set; }

    /// <summary>
    /// Error message if validation failed.
    /// </summary>
    public string? Error { get; set; }

    /// <summary>
    /// Session expiration timestamp (UTC), if available.
    /// </summary>
    public DateTimeOffset? ExpiresAt { get; set; }
}