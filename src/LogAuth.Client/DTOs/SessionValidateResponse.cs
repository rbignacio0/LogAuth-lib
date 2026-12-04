namespace LogAuth.Client.DTOs;

/// <summary>
/// Response DTO from the auth server when validating a session token.
/// </summary>
public class SessionValidateResponse
{
    /// <summary>
    /// Indicates whether the session token is valid.
    /// </summary>
    public bool IsValid { get; set; }

    /// <summary>
    /// The authenticated user profile, if valid.
    /// </summary>
    public UserProfileDto? User { get; set; }

    /// <summary>
    /// Session expiration timestamp (UTC).
    /// </summary>
    public DateTimeOffset? ExpiresAt { get; set; }
}

/// <summary>
/// User profile data transfer object returned by the auth server.
/// </summary>
public class UserProfileDto
{
    /// <summary>
    /// Unique identifier for the user.
    /// </summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>
    /// The user's verified email address.
    /// </summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>
    /// The user's full name.
    /// </summary>
    public string? FullName { get; set; }

    /// <summary>
    /// URL to the user's avatar image.
    /// </summary>
    public string? AvatarUrl { get; set; }

    /// <summary>
    /// Whether the user's email has been verified.
    /// </summary>
    public bool EmailVerified { get; set; }

    /// <summary>
    /// The user's role (e.g., "admin", "manager", "user").
    /// </summary>
    public string? Role { get; set; }
}