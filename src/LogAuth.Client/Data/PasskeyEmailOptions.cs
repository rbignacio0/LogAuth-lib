namespace LogAuth.Client.Data;

/// <summary>
/// SMTP settings used to deliver one-time passkeys.
/// </summary>
public sealed class PasskeyEmailOptions
{
    public string VerificationBaseUrl { get; set; } = string.Empty;

    public string SmtpHost { get; set; } = string.Empty;

    public int SmtpPort { get; set; } = 587;

    public bool EnableSsl { get; set; } = true;

    public string? Username { get; set; }

    public string? Password { get; set; }

    public string FromAddress { get; set; } = string.Empty;

    public string FromName { get; set; } = "Company Auth";

    /// <summary>
    /// SMTPBox API key for authentication and delivery tracking.
    /// </summary>
    public string SmtpBoxApiKey { get; set; } = string.Empty;

    /// <summary>
    /// SMTPBox inbox ID to associate emails with a specific inbox.
    /// </summary>
    public string SmtpBoxInboxId { get; set; } = string.Empty;
}
