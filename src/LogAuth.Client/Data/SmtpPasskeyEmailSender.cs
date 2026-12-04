using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;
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

        var spacedPasskey = string.Join(" ", passkey.ToCharArray());
        var emailContent = CreateEmailContent(spacedPasskey);
        using var message = CreateMessage(
            sender.Address,
            _options.FromName,
            recipient.Address,
            emailContent.Subject,
            emailContent.HtmlBody,
            emailContent.TextBody);

        // Test mode: if SmtpHost is localhost or 127.0.0.1, skip actual SMTP send
        var useTestMode = _options.SmtpHost.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
                          _options.SmtpHost.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase);

        if (useTestMode)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _logger.LogInformation("TEST MODE - Passkey email delivery skipped for localhost SMTP.");
            return;
        }

        using var client = new SmtpClient(_options.SmtpHost, _options.SmtpPort)
        {
            EnableSsl = _options.EnableSsl,
            DeliveryMethod = SmtpDeliveryMethod.Network
        };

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

    public async Task SendVerificationEmailAsync(
        string emailAddress,
        string token,
        string callbackUrl,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.SmtpHost) ||
            string.IsNullOrWhiteSpace(_options.FromAddress))
        {
            throw new InvalidOperationException(
                "Verification email is not configured. Configure Email__SmtpHost and Email__FromAddress.");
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

        var emailContent = CreateVerificationEmailContent(token, callbackUrl);
        using var message = CreateMessage(
            sender.Address,
            _options.FromName,
            recipient.Address,
            emailContent.Subject,
            emailContent.HtmlBody,
            emailContent.TextBody);

        var useTestMode = _options.SmtpHost.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
                          _options.SmtpHost.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase);

        if (useTestMode)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _logger.LogInformation("TEST MODE - Verification email delivery skipped for localhost SMTP.");
            return;
        }

        using var client = new SmtpClient(_options.SmtpHost, _options.SmtpPort)
        {
            EnableSsl = _options.EnableSsl,
            DeliveryMethod = SmtpDeliveryMethod.Network
        };

        if (!string.IsNullOrWhiteSpace(_options.Username))
        {
            if (string.IsNullOrEmpty(_options.Password))
            {
                throw new InvalidOperationException("Email__SmtpPassword is required when Email__Username is configured.");
            }

            client.Credentials = new NetworkCredential(_options.Username, _options.Password);
        }

        await client.SendMailAsync(message, cancellationToken);
        _logger.LogInformation("Verification email sent.");
    }

    internal static MailMessage CreateMessage(
        string fromAddress,
        string fromName,
        string emailAddress,
        string subject,
        string htmlBody,
        string textBody)
    {
        var message = new MailMessage
        {
            From = new MailAddress(fromAddress, fromName),
            Subject = subject,
            SubjectEncoding = Encoding.UTF8,
            BodyEncoding = Encoding.UTF8
        };
        message.To.Add(new MailAddress(emailAddress));
        message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(
            htmlBody,
            Encoding.UTF8,
            MediaTypeNames.Text.Html));
        message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(
            textBody,
            Encoding.UTF8,
            MediaTypeNames.Text.Plain));
        return message;
    }

    internal static (string Subject, string HtmlBody, string TextBody) CreateVerificationEmailContent(string token, string callbackUrl)
    {
        var encodedToken = System.Net.WebUtility.HtmlEncode(token);
        var encodedCallbackUrl = System.Net.WebUtility.HtmlEncode(callbackUrl);
        return (
            Subject: "LogAuth - Verify Your Email Address",
            HtmlBody: string.Join(Environment.NewLine,
                "<!DOCTYPE html>",
                "<html>",
                "<body style=\"font-family: Arial, sans-serif; font-size: 16px;\">",
                "<p>Hi!</p>",
                "<p>Please verify your email address to complete your LogAuth registration.</p>",
                $"<p><a href=\"{encodedCallbackUrl}\" style=\"background: #2563eb; color: #ffffff; padding: 10px 20px; text-decoration: none; border-radius: 4px;\">Verify Email</a></p>",
                $"<p>Or copy and paste this token: <strong>{encodedToken}</strong></p>",
                "<p>This verification link will expire in 24 hours. DO NOT share this link with anyone.</p>",
                "</body>",
                "</html>"),
            TextBody: string.Join(Environment.NewLine,
                "Hi!",
                string.Empty,
                "Please verify your email address to complete your LogAuth registration.",
                string.Empty,
                $"  Verification token: {token}",
                string.Empty,
                $"  Verification URL: {callbackUrl}",
                string.Empty,
                "This verification link will expire in 24 hours. DO NOT share this link with anyone."));
    }

    internal static (string Subject, string HtmlBody, string TextBody) CreateEmailContent(string spacedPasskey)
    {
        var encodedPasskey = WebUtility.HtmlEncode(spacedPasskey);
        return (
            Subject: "Log Authorization - Authorization Request",
            HtmlBody: string.Join(Environment.NewLine,
                "<!DOCTYPE html>",
                "<html>",
                "<body style=\"font-family: Arial, sans-serif; font-size: 16px;\">",
                "<p>Hi!</p>",
                "<p>To login, please enter this pass key:</p>",
                $"<p style=\"font-size: 20px;\"><strong>{encodedPasskey}</strong></p>",
                $"<p>This code will only be valid for {PasskeyService.DefaultExpirationMinutes} minutes. DO NOT share this code with anyone.</p>",
                "</body>",
                "</html>"),
            TextBody: string.Join(Environment.NewLine,
                "Hi!",
                string.Empty,
                "To login, please enter this pass key:",
                string.Empty,
                $"  {spacedPasskey}",
                string.Empty,
                $"This code will only be valid for {PasskeyService.DefaultExpirationMinutes} minutes. DO NOT share this code with anyone."));
    }
}