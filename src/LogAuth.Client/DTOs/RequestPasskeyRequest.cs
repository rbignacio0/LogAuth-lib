namespace LogAuth.Client.DTOs;

/// <summary>
/// Request DTO for requesting a new passkey for an existing user.
/// </summary>
public class RequestPasskeyRequest
{
    /// <summary>
    /// The user's email address.
    /// </summary>
    public string Email { get; set; } = string.Empty;
}

/// <summary>
/// Response DTO for passkey request.
/// </summary>
public class RequestPasskeyResponse
{
    /// <summary>
    /// Indicates whether the passkey request was handled successfully.
    /// </summary>
    public bool Success { get; set; }

    /// <summary>
    /// Indicates that the user must verify their email before requesting a passkey.
    /// </summary>
    public bool RequiresEmailVerification { get; set; }

    /// <summary>
    /// User-facing result message.
    /// </summary>
    public string? Message { get; set; }

    /// <summary>
    /// Error message if passkey generation or delivery failed.
    /// </summary>
    public string? Error { get; set; }
}