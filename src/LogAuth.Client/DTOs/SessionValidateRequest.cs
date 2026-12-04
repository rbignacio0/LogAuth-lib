namespace LogAuth.Client.DTOs;

/// <summary>
/// Request DTO for validating a session token with the auth server.
/// </summary>
public class SessionValidateRequest
{
    /// <summary>
    /// The session token to validate.
    /// </summary>
    public string Token { get; set; } = string.Empty;
}