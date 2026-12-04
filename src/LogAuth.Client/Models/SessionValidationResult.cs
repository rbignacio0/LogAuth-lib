namespace LogAuth.Client.Models;

/// <summary>
/// Detailed result from session validation, including raw token info.
/// </summary>
public class SessionValidationResult
{
    /// <summary>
    /// Indicates whether the session token is valid.
    /// </summary>
    public bool IsValid { get; set; }

    /// <summary>
    /// The session token that was validated.
    /// </summary>
    public string Token { get; set; } = string.Empty;

    /// <summary>
    /// The authenticated user profile.
    /// </summary>
    public UserProfile? User { get; set; }

    /// <summary>
    /// Error message if validation failed.
    /// </summary>
    public string? Error { get; set; }

    /// <summary>
    /// Session expiration timestamp (UTC).
    /// </summary>
    public DateTimeOffset? ExpiresAt { get; set; }
}