using LogAuth.Client.Models;

namespace LogAuth.Client.Data;

/// <summary>
/// Service contract for validating SSO sessions directly against PostgreSQL using EF Core.
/// </summary>
public interface ISessionValidationService
{
    /// <summary>
    /// Validates a session token against the PostgreSQL database.
    /// </summary>
    /// <param name="token">The session token to validate.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Authentication result with user profile if valid.</returns>
    Task<AuthResult> ValidateSessionAsync(string token, CancellationToken cancellationToken = default);
}