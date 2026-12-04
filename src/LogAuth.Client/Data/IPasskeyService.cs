using LogAuth.Client.DTOs;

namespace LogAuth.Client.Data;

/// <summary>
/// Service contract for passkey operations: generation, validation, and consumption.
/// </summary>
public interface IPasskeyService
{
    /// <summary>
    /// Generates a new 6-digit passkey for the specified user.
    /// </summary>
    /// <param name="userId">The user ID to generate a passkey for.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>The generated passkey code.</returns>
    Task<string> GeneratePasskeyAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Validates and consumes a passkey for the specified user.
    /// Marks the passkey as used upon successful validation.
    /// </summary>
    /// <param name="userId">The user ID to validate the passkey for.</param>
    /// <param name="code">The 6-digit passkey code.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>True if the passkey is valid and was consumed; false otherwise.</returns>
    Task<bool> ValidateAndConsumePasskeyAsync(Guid userId, string code, CancellationToken cancellationToken = default);

    /// <summary>
    /// Marks a passkey as used so it cannot be redeemed.
    /// </summary>
    Task InvalidatePasskeyAsync(Guid userId, string code, CancellationToken cancellationToken = default);
}

/// <summary>
/// Service contract for user registration operations.
/// </summary>
public interface IRegistrationService
{
    /// <summary>
    /// Registers a user and sends an email verification token.
    /// </summary>
    /// <param name="request">The registration request.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Registration result. A passkey is issued only after email verification.</returns>
    Task<RegisterResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Requests a new passkey for an existing user (for login).
    /// </summary>
    /// <param name="request">The passkey request containing the user's email.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Passkey request result.</returns>
    Task<RequestPasskeyResponse> RequestPasskeyAsync(RequestPasskeyRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Authenticates a user with email and passkey, creating a session.
    /// </summary>
    /// <param name="request">The login request with email and passkey.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Login result with session token if successful.</returns>
    Task<LoginWithPasskeyResponse> LoginWithPasskeyAsync(LoginWithPasskeyRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Verifies a user's email address using a one-time verification token.
    /// After verification, the user can log in with passkey, Google, or Facebook.
    /// </summary>
    /// <param name="request">The email verification request.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Verification result.</returns>
    Task<VerifyEmailResponse> VerifyEmailAsync(VerifyEmailRequest request, CancellationToken cancellationToken = default);
}