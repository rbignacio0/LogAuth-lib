namespace LogAuth.Client.DTOs;

/// <summary>
/// Request DTO for login with email and 6-digit passkey.
/// </summary>
public class LoginWithPasskeyRequest
{
    /// The user's email address.
    /// </summary>
    public string Email { get; set; } = string.Empty;

    /// The 6-digit passkey.
    /// </summary>
    public string Passkey { get; set; } = string.Empty;
}

/// <summary>
/// Response DTO for passkey login.
/// </summary>
public class LoginWithPasskeyResponse
{
    /// Indicates whether login was successful.
    /// </summary>
    public bool Success { get; set; }

    /// The session token (cookie value) if login succeeded.
    /// </summary>
    public string? SessionToken { get; set; }

    /// The user's profile information.
    /// </summary>
    public UserProfileDto? User { get; set; }

    /// Error message if login failed.
    /// </summary>
    public string? Error { get; set; }
}