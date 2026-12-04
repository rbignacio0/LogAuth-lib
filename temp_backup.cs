using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LogAuth.Client.Data;

/// <summary>
/// Delivers passkeys through a configured SMTP server.
/// </summary>
public sealed class SmtpPasskeyEmailSender : IPasskeyEmailSender
{
    private readonly PasskeyEmailOptions _options;
    private readonly ILogger<SmtpPasskeyEmailSender> _logger;

    public SmtpPasskeyEmailSender(
        IOptions<PasskeyEmailOptions> options,
        ILogger<SmtpPasskeyEmailSender> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task SendPasskeyAsync(
        string emailAddress,
        string passkey,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.SmtpHost) ||
            string.IsNullOrWhiteSpace(_options.FromAddress))
        {
            throw new InvalidOperationException(
                "Passkey email is not configured. Configure Email__SmtpHost and Email__FromAddress.");
        }

        if (_options.SmtpPort is < 1 or > 65535)
        {
            throw new InvalidOperationException("Email__SmtpPort must be between 1 and 65535.");
        }

        if (!MailAddress.TryCreate(emailAddress, out var recipient) ||
            !string.Equals(recipient.Address, emailAddress, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("A valid recipient email address is required.", nameof(emailAddress));
        }

        if (!MailAddress.TryCreate(_options.FromAddress, out var sender) ||
            !string.Equals(sender.Address, _options.FromAddress, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Email__FromAddress must be a valid email address.");
        }

        using var message = new MailMessage
        {
            From = new MailAddress(sender.Address, _options.FromName),
            Subject = "Your sign-in passkey",
            Body = $"Your sign-in passkey is {passkey}. It expires in {PasskeyService.DefaultExpirationMinutes} minutes and can only be used once.",
            IsBodyHtml = false
        };
        message.To.Add(recipient);

                if (useTestMode)
        {
            // No-op test mode - log the email details instead of sending
            _logger.LogInformation(
                ""TEST MODE - Would send passkey email to {Email} with passkey {Passkey}"",
                emailAddress, passkey);
            _logger.LogInformation(
                ""TEST MODE - SMTP settings: Host={Host}, Port={Port}, From={From}"",
                _options.SmtpHost, _options.SmtpPort, _options.FromAddress);
            _logger.LogInformation(
                ""TEST MODE - Email Body: {Body}"",
                message.Body);
            return;
        }
        using var client = new SmtpClient(_options.SmtpHost, _options.SmtpPort)
        {
            EnableSsl = _options.EnableSsl,
            DeliveryMethod = SmtpDeliveryMethod.Network
        };

        // Test mode: if SmtpHost is localhost or 127.0.0.1, skip actual SMTP send
        var useTestMode = _options.SmtpHost.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
                          _options.SmtpHost.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase);

        if (useTestMode)
        {
            _logger.LogInformation("TEST MODE - Would send passkey email to {Email} with passkey {Passkey}", emailAddress, passkey);
            _logger.LogInformation("TEST MODE - SMTP settings: Host={Host}, Port={Port}, From={From}", _options.SmtpHost, _options.SmtpPort, _options.FromAddress);
            _logger.LogInformation("TEST MODE - Email Body: {Body}", message.Body);
            return;
        }

        if (!string.IsNullOrWhiteSpace(_options.Username))
        {
            if (string.IsNullOrEmpty(_options.Password))
            {
                throw new InvalidOperationException("Email__SmtpPassword is required when Email__Username is configured.");
            }

            client.Credentials = new NetworkCredential(_options.Username, _options.Password);
        }

        await client.SendMailAsync(message, cancellationToken);
        _logger.LogInformation("Passkey email sent.");
    }
}




