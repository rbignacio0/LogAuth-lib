namespace LogAuth.Client.DTOs;

/// <summary>
/// Request DTO for verifying a user's email address using a one-time verification token.
/// </summary>
public class VerifyEmailRequest
{
    /// <summary>
    /// The user's email address.
    /// </summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>
    /// The one-time verification token sent to the user's email address.
    /// </summary>
    public string Token { get; set; } = string.Empty;
}

/// <summary>
/// Response DTO for email verification.
/// </summary>
public class VerifyEmailResponse
{
    /// <summary>
    /// Indicates whether email verification was successful.
    /// </summary>
    public bool Success { get; set; }

    /// <summary>
    /// Error message if verification failed.
    /// </summary>
    public string? Error { get; set; }
}
