namespace LogAuth.Client.Models;

/// <summary>
/// Represents an authenticated user profile returned by the session validation service.
/// </summary>
public class UserProfile
{
    /// <summary>
    /// Unique identifier for the user.
    /// </summary>
    public string UserId { get; set; } = string.Empty;

    /// <summary>
    /// The user's verified email address (used as the primary username).
    /// </summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>
    /// The user's full name.
    /// </summary>
    public string? FullName { get; set; }

    /// <summary>
    /// URL to the user's avatar image, if available.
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