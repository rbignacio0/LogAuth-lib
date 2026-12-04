using LogAuth.Client.Data;
using LogAuth.Client.DTOs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace LogAuth.Client.Tests;

public class RegistrationServiceTests
{
    [Fact]
    public void BuildVerificationCallbackUrl_EncodesEmailAndTokenOnConfiguredLogAuthEndpoint()
    {
        const string email = "user+verify@example.com";
        const string token = "token/+==";

        var callbackUrl = RegistrationService.BuildVerificationCallbackUrl(
            "https://auth.example.org/verify-email?source=registration",
            email,
            token);
        var uri = new Uri(callbackUrl);
        var query = System.Web.HttpUtility.ParseQueryString(uri.Query);

        Assert.Equal("https://auth.example.org/verify-email", uri.GetLeftPart(UriPartial.Path));
        Assert.Equal("registration", query["source"]);
        Assert.Equal(email, query["email"]);
        Assert.Equal(token, query["token"]);
    }

    [Fact]
    public void BuildVerificationCallbackUrl_RejectsNonHttpScheme()
    {
        Assert.Throws<InvalidOperationException>(() =>
            RegistrationService.BuildVerificationCallbackUrl(
                "javascript:alert(1)",
                "user@example.com",
                "token"));
    }

    [Fact]
    public async Task RegisterAsync_WithValidEmail_SavesUserAndSendsVerificationEmail()
    {
        await using var dbContext = CreateDbContext();
        var emailSender = new Mock<IPasskeyEmailSender>();
        emailSender
            .Setup(sender => sender.SendVerificationEmailAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var service = CreateService(dbContext, emailSender.Object);
        var requestStartedAt = DateTimeOffset.UtcNow;

        var response = await service.RegisterAsync(new RegisterRequest
        {
            Email = " user@example.com ",
            FullName = "Test User"
        });

        Assert.True(response.Success);
        Assert.True(response.EmailVerificationSent);
        Assert.Null(response.Passkey);
        Assert.Equal("user@example.com", response.Email);

        var user = await dbContext.Users.SingleAsync();
        Assert.Equal("Test User", user.FullName);
        Assert.False(user.EmailVerified);
        Assert.False(string.IsNullOrWhiteSpace(user.EmailVerificationToken));
        Assert.InRange(
            user.EmailVerificationTokenExpiresAt!.Value,
            requestStartedAt.AddHours(RegistrationService.DefaultVerificationTokenExpirationHours),
            DateTimeOffset.UtcNow.AddHours(RegistrationService.DefaultVerificationTokenExpirationHours));

        emailSender.Verify(sender => sender.SendVerificationEmailAsync(
            user.Email,
            user.EmailVerificationToken!,
            It.Is<string>(url =>
                url.StartsWith("https://logauth.example/verify-email?", StringComparison.Ordinal) &&
                url.Contains("email=user%40example.com", StringComparison.Ordinal) &&
                url.Contains($"token={Uri.EscapeDataString(user.EmailVerificationToken!)}", StringComparison.Ordinal)),
            It.IsAny<CancellationToken>()), Times.Once);
        emailSender.Verify(sender => sender.SendPasskeyAsync(
            It.IsAny<string>(),
            It.IsAny<string>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RegisterAsync_WhenVerificationEmailFails_DeletesNewAccount()
    {
        await using var dbContext = CreateDbContext();
        var emailSender = new Mock<IPasskeyEmailSender>();
        emailSender
            .Setup(sender => sender.SendVerificationEmailAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("SMTP unavailable."));
        var eventLogger = new Mock<IDatabaseAuthEventLogger>();
        eventLogger
            .Setup(logger => logger.WriteAuditAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<Guid?>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        eventLogger
            .Setup(logger => logger.WriteErrorAsync(
                It.IsAny<string>(),
                It.IsAny<Guid?>(),
                It.IsAny<Exception>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var service = CreateService(dbContext, emailSender.Object, databaseAuthEventLogger: eventLogger.Object);

        var response = await service.RegisterAsync(new RegisterRequest
        {
            Email = "user@example.com",
            FullName = "Test User"
        });

        Assert.False(response.Success);
        Assert.False(response.EmailVerificationSent);
        Assert.True(response.AccountDeleted);
        Assert.Equal("user@example.com", response.Email);
        Assert.Contains("account was deleted", response.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(await dbContext.Users.ToListAsync());
        eventLogger.Verify(logger => logger.WriteErrorAsync(
            "registration.verification_email",
            It.IsAny<Guid?>(),
            It.IsAny<Exception>(),
            It.IsAny<CancellationToken>()), Times.Once);
        eventLogger.Verify(logger => logger.WriteAuditAsync(
            "registration.completed",
            "account_deleted_email_failed",
            It.IsAny<Guid?>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RegisterAsync_WhenExistingAccountEmailFails_DeletesAccountAndRelatedRecords()
    {
        await using var dbContext = CreateDbContext();
        var existingUser = new User
        {
            Id = Guid.NewGuid(),
            Email = "existing@example.com",
            EmailVerified = true,
            Role = "user",
            CreatedAt = DateTimeOffset.UtcNow
        };
        existingUser.OAuthAccounts.Add(new OAuthAccount
        {
            Id = Guid.NewGuid(),
            UserId = existingUser.Id,
            Provider = "supabase:google",
            ProviderAccountId = Guid.NewGuid().ToString(),
            CreatedAt = DateTimeOffset.UtcNow,
            User = existingUser
        });
        existingUser.Sessions.Add(new Session
        {
            Token = Guid.NewGuid().ToString("N"),
            UserId = existingUser.Id,
            ExpiresAt = DateTimeOffset.UtcNow.AddDays(1),
            User = existingUser
        });
        dbContext.Passkeys.Add(new Passkey
        {
            Id = Guid.NewGuid(),
            UserId = existingUser.Id,
            Code = "123456",
            ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(10),
            CreatedAt = DateTimeOffset.UtcNow,
            User = existingUser
        });
        dbContext.Users.Add(existingUser);
        await dbContext.SaveChangesAsync();

        var emailSender = new Mock<IPasskeyEmailSender>();
        emailSender
            .Setup(sender => sender.SendVerificationEmailAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("SMTP unavailable."));
        var service = CreateService(dbContext, emailSender.Object);

        var response = await service.RegisterAsync(new RegisterRequest
        {
            Email = existingUser.Email
        });

        Assert.False(response.Success);
        Assert.False(response.EmailVerificationSent);
        Assert.True(response.AccountDeleted);
        Assert.Contains("account was deleted", response.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(await dbContext.Users.ToListAsync());
        Assert.Empty(await dbContext.OAuthAccounts.ToListAsync());
        Assert.Empty(await dbContext.Sessions.ToListAsync());
        Assert.Empty(await dbContext.Passkeys.ToListAsync());
    }

    [Fact]
    public async Task RegisterAsync_WithCallbackUrl_SendsEmailToProvidedCallback()
    {
        await using var dbContext = CreateDbContext();
        var emailSender = new Mock<IPasskeyEmailSender>();
        emailSender
            .Setup(sender => sender.SendVerificationEmailAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var service = CreateService(dbContext, emailSender.Object);
        const string callbackUrl = "https://app.example.org/verify-email";

        var response = await service.RegisterAsync(new RegisterRequest
        {
            Email = "user@example.com",
            CallbackUrl = callbackUrl
        });

        Assert.True(response.Success);
        emailSender.Verify(sender => sender.SendVerificationEmailAsync(
            "user@example.com",
            It.IsAny<string>(),
            It.Is<string>(url => url.StartsWith(
                "https://app.example.org/verify-email?email=user%40example.com&token=",
                StringComparison.Ordinal)),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RegisterAsync_WithInvalidEmail_DoesNotSaveOrSendEmail()
    {
        await using var dbContext = CreateDbContext();
        var emailSender = new Mock<IPasskeyEmailSender>();
        var service = CreateService(dbContext, emailSender.Object);

        var response = await service.RegisterAsync(new RegisterRequest { Email = "invalid-email" });

        Assert.False(response.Success);
        Assert.Equal("A valid email address is required.", response.Error);
        Assert.Empty(await dbContext.Users.ToListAsync());
        emailSender.Verify(sender => sender.SendVerificationEmailAsync(
            It.IsAny<string>(),
            It.IsAny<string>(),
            It.IsAny<string>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RequestPasskeyAsync_WithUnverifiedEmail_SendsVerificationEmailInsteadOfPasskey()
    {
        await using var dbContext = CreateDbContext();
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = "user@example.com",
            EmailVerified = false
        };
        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync();

        var emailSender = new Mock<IPasskeyEmailSender>();
        emailSender
            .Setup(sender => sender.SendVerificationEmailAsync(
                user.Email,
                It.IsAny<string>(),
                It.Is<string>(url => url.StartsWith("https://logauth.example/verify-email?", StringComparison.Ordinal)),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var passkeyService = new Mock<IPasskeyService>();
        var service = CreateService(dbContext, emailSender.Object, passkeyService.Object);

        var response = await service.RequestPasskeyAsync(new RequestPasskeyRequest { Email = user.Email });

        Assert.True(response.Success);
        Assert.True(response.RequiresEmailVerification);
        Assert.Contains("verification email has been sent", response.Message, StringComparison.OrdinalIgnoreCase);
        Assert.False(string.IsNullOrWhiteSpace(user.EmailVerificationToken));
        Assert.True(user.EmailVerificationTokenExpiresAt > DateTimeOffset.UtcNow);
        emailSender.Verify(sender => sender.SendVerificationEmailAsync(
            user.Email,
            user.EmailVerificationToken!,
            It.Is<string>(url =>
                url.StartsWith("https://logauth.example/verify-email?", StringComparison.Ordinal) &&
                url.Contains("email=user%40example.com", StringComparison.Ordinal) &&
                url.Contains($"token={Uri.EscapeDataString(user.EmailVerificationToken!)}", StringComparison.Ordinal)),
            It.IsAny<CancellationToken>()), Times.Once);
        emailSender.Verify(sender => sender.SendPasskeyAsync(
            It.IsAny<string>(),
            It.IsAny<string>(),
            It.IsAny<CancellationToken>()), Times.Never);
        passkeyService.Verify(passkey => passkey.GeneratePasskeyAsync(
            It.IsAny<Guid>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task VerifyEmailAsync_WithValidToken_VerifiesUserAndConsumesToken()
    {
        await using var dbContext = CreateDbContext();
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = "user@example.com",
            EmailVerified = false,
            EmailVerificationToken = "valid-token",
            EmailVerificationTokenExpiresAt = DateTimeOffset.UtcNow.AddHours(1)
        };
        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync();
        var service = CreateService(dbContext, Mock.Of<IPasskeyEmailSender>());

        var response = await service.VerifyEmailAsync(new VerifyEmailRequest
        {
            Email = user.Email,
            Token = "valid-token"
        });

        Assert.True(response.Success);
        Assert.True(user.EmailVerified);
        Assert.Null(user.EmailVerificationToken);
        Assert.Null(user.EmailVerificationTokenExpiresAt);
    }

    [Fact]
    public async Task VerifyEmailAsync_WithExpiredToken_DoesNotVerifyUser()
    {
        await using var dbContext = CreateDbContext();
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = "user@example.com",
            EmailVerified = false,
            EmailVerificationToken = "expired-token",
            EmailVerificationTokenExpiresAt = DateTimeOffset.UtcNow.AddMinutes(-1)
        };
        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync();
        var service = CreateService(dbContext, Mock.Of<IPasskeyEmailSender>());

        var response = await service.VerifyEmailAsync(new VerifyEmailRequest
        {
            Email = user.Email,
            Token = "expired-token"
        });

        Assert.False(response.Success);
        Assert.Contains("expired", response.Error, StringComparison.OrdinalIgnoreCase);
        Assert.False(user.EmailVerified);
    }

    private static AuthDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<AuthDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(warnings => warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        return new AuthDbContext(options);
    }

    private static RegistrationService CreateService(
        AuthDbContext dbContext,
        IPasskeyEmailSender emailSender,
        IPasskeyService? passkeyService = null,
        IDatabaseAuthEventLogger? databaseAuthEventLogger = null)
    {
        var eventLoggerMock = new Mock<IDatabaseAuthEventLogger>();
        eventLoggerMock
            .Setup(logger => logger.WriteAuditAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<Guid?>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        eventLoggerMock
            .Setup(logger => logger.WriteErrorAsync(
                It.IsAny<string>(),
                It.IsAny<Guid?>(),
                It.IsAny<Exception>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var eventLogger = databaseAuthEventLogger ?? eventLoggerMock.Object;

        return new RegistrationService(
            dbContext,
            passkeyService ?? Mock.Of<IPasskeyService>(),
            emailSender,
            eventLogger,
            Options.Create(new PasskeyEmailOptions
            {
                VerificationBaseUrl = "https://logauth.example/verify-email"
            }),
            NullLogger<RegistrationService>.Instance);
    }
}
