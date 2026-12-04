namespace LogAuth.Client.Data;

/// <summary>
/// Sends one-time passkeys and email verification tokens to their account email address.
/// </summary>
public interface IPasskeyEmailSender
{
    Task SendPasskeyAsync(string emailAddress, string passkey, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sends a one-time email verification token to the user's email address.
    /// </summary>
    /// <param name="emailAddress">The recipient's email address.</param>
    /// <param name="token">The verification token.</param>
    /// <param name="callbackUrl">The URL the user should visit to complete verification.</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    Task SendVerificationEmailAsync(string emailAddress, string token, string callbackUrl, CancellationToken cancellationToken = default);
}
