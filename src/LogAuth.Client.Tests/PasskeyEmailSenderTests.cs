using LogAuth.Client.Data;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace LogAuth.Client.Tests;

public class PasskeyEmailSenderTests
{
    [Fact]
    public void CreateMessage_AddsHtmlAndPlainTextAlternatives()
    {
        using var message = SmtpPasskeyEmailSender.CreateMessage(
            "noreply@example.com",
            "LogAuth",
            "user@example.com",
            "Verify your email",
            "<!DOCTYPE html><html><body><p>Verify</p></body></html>",
            "Verify");

        Assert.Equal(2, message.AlternateViews.Count);
        Assert.Equal("text/html", message.AlternateViews[0].ContentType.MediaType);
        Assert.Equal("text/plain", message.AlternateViews[1].ContentType.MediaType);
        Assert.Equal(Encoding.UTF8.WebName, message.AlternateViews[0].ContentType.CharSet);
        Assert.Equal(Encoding.UTF8.WebName, message.AlternateViews[1].ContentType.CharSet);
    }

    [Fact]
    public void CreateVerificationEmailContent_FormatsHtmlLinkAndPlainTextAlternative()
    {
        const string token = "verification-token";
        const string callbackUrl = "https://auth.example.com/verify-email?email=user%40example.com&token=verification-token";

        var (subject, htmlBody, textBody) =
            SmtpPasskeyEmailSender.CreateVerificationEmailContent(token, callbackUrl);

        Assert.Equal("LogAuth - Verify Your Email Address", subject);
        Assert.StartsWith("<!DOCTYPE html>", htmlBody);
        Assert.Contains(
            "href=\"https://auth.example.com/verify-email?email=user%40example.com&amp;token=verification-token\"",
            htmlBody);
        Assert.Contains("<strong>verification-token</strong>", htmlBody);
        Assert.DoesNotContain("](https://", htmlBody);
        Assert.Contains($"Verification URL: {callbackUrl}", textBody);
        Assert.Contains($"Verification token: {token}", textBody);
    }

    [Fact]
    public void CreateEmailContent_FormatsPasskeyAndExpiration()
    {
        var (subject, htmlBody, textBody) = SmtpPasskeyEmailSender.CreateEmailContent("1 2 3 4 5 6");

        Assert.Equal("Log Authorization - Authorization Request", subject);
        Assert.Contains("<p>Hi!</p>", htmlBody);
        Assert.Contains("<p>To login, please enter this pass key:</p>", htmlBody);
        Assert.Contains("<p style=\"font-size: 20px;\"><strong>1 2 3 4 5 6</strong></p>", htmlBody);
        Assert.Contains("10 minutes. DO NOT share this code with anyone.", htmlBody);
        Assert.Equal(
            string.Join(Environment.NewLine,
                "Hi!",
                string.Empty,
                "To login, please enter this pass key:",
                string.Empty,
                "  1 2 3 4 5 6",
                string.Empty,
                "This code will only be valid for 10 minutes. DO NOT share this code with anyone."),
            textBody);
    }

    [Fact]
    public async Task SendPasskeyAsync_WithoutSmtpConfiguration_ThrowsConfigurationError()
    {
        var sender = new SmtpPasskeyEmailSender(
            Options.Create(new PasskeyEmailOptions()),
            NullLogger<SmtpPasskeyEmailSender>.Instance);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => sender.SendPasskeyAsync("user@example.com", "123456"));

        Assert.Contains("Email__SmtpHost", exception.Message);
    }

    [Fact]
    public async Task SendPasskeyAsync_WithInvalidRecipient_ThrowsBeforeConnecting()
    {
        var sender = new SmtpPasskeyEmailSender(
            Options.Create(new PasskeyEmailOptions
            {
                SmtpHost = "smtp.example.com",
                FromAddress = "no-reply@example.com"
            }),
            NullLogger<SmtpPasskeyEmailSender>.Instance);

        await Assert.ThrowsAsync<ArgumentException>(
            () => sender.SendPasskeyAsync("not-an-email", "123456"));
    }

    [Fact]
    public async Task SendPasskeyAsync_WithLocalhostSmtp_DoesNotLogSensitiveData()
    {
        var options = new PasskeyEmailOptions
        {
            SmtpHost = "localhost",
            SmtpPort = 587,
            FromAddress = "noreply@smtpbox.dev",
            FromName = "LogAuth"
        };
        var logger = new RecordingLogger<SmtpPasskeyEmailSender>();

        var sender = new SmtpPasskeyEmailSender(
            Options.Create(options),
            logger);

        var passkey = "123456";
        await sender.SendPasskeyAsync("rbignacio@gmail.com", passkey);

        var logMessage = Assert.Single(logger.Messages);
        Assert.Contains("TEST MODE", logMessage);
        Assert.DoesNotContain(passkey, logMessage);
        Assert.DoesNotContain("rbignacio@gmail.com", logMessage);
    }

    [Fact]
    public async Task SendPasskeyAsync_WithCancelledTokenInLocalhostTestMode_ThrowsCancellation()
    {
        var sender = new SmtpPasskeyEmailSender(
            Options.Create(new PasskeyEmailOptions
            {
                SmtpHost = "localhost",
                FromAddress = "noreply@example.com"
            }),
            NullLogger<SmtpPasskeyEmailSender>.Instance);
        using var cancellationSource = new CancellationTokenSource();
        await cancellationSource.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => sender.SendPasskeyAsync("user@example.com", "123456", cancellationSource.Token));
    }

    private sealed class RecordingLogger<T> : ILogger<T>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Messages.Add(formatter(state, exception));
        }
    }
}
