namespace LogAuth.Client.DTOs;

/// <summary>
/// Request DTO for user registration with email address.
/// </summary>
public class RegisterRequest
{
    /// <summary>
    /// The user's email address (used as the primary username).
    /// </summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>
    /// The user's full name (optional).
    /// </summary>
    public string? FullName { get; set; }

    /// <summary>
    /// Optional callback URL included in the email verification link.
    /// </summary>
    public string? CallbackUrl { get; set; }
}

/// <summary>
/// Response DTO for user registration.
/// </summary>
public class RegisterResponse
{
    /// <summary>
    /// Indicates whether registration was successful.
    /// </summary>
    public bool Success { get; set; }

    /// <summary>
    /// Legacy property retained for compatibility. Registration does not return a passkey.
    /// </summary>
    public string? Passkey { get; set; }

    /// <summary>
    /// The user's ID.
    /// </summary>
    public string UserId { get; set; } = string.Empty;

    /// <summary>
    /// The user's email address.
    /// </summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>
    /// Indicates whether the verification email was sent.
    /// </summary>
    public bool EmailVerificationSent { get; set; }

    /// <summary>
    /// Indicates whether the user account was deleted after verification email delivery failed.
    /// </summary>
    public bool AccountDeleted { get; set; }

    /// <summary>
    /// Error message if registration failed.
    /// </summary>
    public string? Error { get; set; }
}