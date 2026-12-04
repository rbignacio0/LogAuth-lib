using LogAuth.Client.Models;

namespace LogAuth.Client.AuthService;

/// <summary>
/// Service contract for validating SSO sessions against the central authentication server.
/// </summary>
public interface IAuthService
{
    /// <summary>
    /// Validates a session token by calling the central authentication server.
    /// </summary>
    /// <param name="token">The session token to validate.</param>
    /// <param name="cancellationToken">A cancellation token to observe while waiting for the task to complete.</param>
    /// <returns>A task that represents the asynchronous validation operation. The result contains the validation outcome and user profile.</returns>
    Task<AuthResult> ValidateSessionAsync(string token, CancellationToken cancellationToken = default);
}