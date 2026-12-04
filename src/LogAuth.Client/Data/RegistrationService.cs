using System.Security.Cryptography;
using LogAuth.Client.DTOs;
using LogAuth.Client.Exceptions;
using LogAuth.Client.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Net.Mail;

namespace LogAuth.Client.Data;

/// <summary>
/// Implementation of <see cref="IRegistrationService"/> for user registration,
/// passkey requests, and passkey-based login.
/// </summary>
public class RegistrationService : IRegistrationService
{
    private readonly AuthDbContext _dbContext;
    private readonly IPasskeyService _passkeyService;
    private readonly IPasskeyEmailSender _passkeyEmailSender;
    private readonly IDatabaseAuthEventLogger _databaseAuthEventLogger;
    private readonly PasskeyEmailOptions _emailOptions;
    private readonly ILogger<RegistrationService> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="RegistrationService"/> class.
    /// </summary>
    public RegistrationService(
        AuthDbContext dbContext,
        IPasskeyService passkeyService,
        IPasskeyEmailSender passkeyEmailSender,
        IDatabaseAuthEventLogger databaseAuthEventLogger,
        IOptions<PasskeyEmailOptions> emailOptions,
        ILogger<RegistrationService> logger)
    {
        _dbContext = dbContext;
        _passkeyService = passkeyService;
        _passkeyEmailSender = passkeyEmailSender;
        _databaseAuthEventLogger = databaseAuthEventLogger;
        _emailOptions = emailOptions.Value;
        _logger = logger;
    }

    /// <summary>
    /// Default email verification token expiration window in hours (24 hours).
    /// </summary>
    public const int DefaultVerificationTokenExpirationHours = 24;

    public async Task<RegisterResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default)
    {
        if (!IsValidEmail(request.Email))
        {
            return new RegisterResponse { Success = false, Error = "A valid email address is required." };
        }

        var email = request.Email.Trim();

        User user;
        bool isNewUser;
        string verificationToken;
        try
        {
            await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

            var existingUser = await _dbContext.Users
                .FirstOrDefaultAsync(u => u.Email == email, cancellationToken);

            if (existingUser is not null)
            {
                user = existingUser;
                isNewUser = false;
                _logger.LogInformation("User {Email} already exists.", email);
            }
            else
            {
                user = new User
                {
                    Id = Guid.NewGuid(),
                    Email = email,
                    FullName = request.FullName,
                    EmailVerified = false,
                    Role = "user",
                    CreatedAt = DateTimeOffset.UtcNow
                };
                _dbContext.Users.Add(user);
                isNewUser = true;
                _logger.LogInformation("Registered new user {Email} with ID {UserId}.", email, user.Id);
            }

            verificationToken = GenerateVerificationToken();
            user.EmailVerificationToken = verificationToken;
            user.EmailVerificationTokenExpiresAt =
                DateTimeOffset.UtcNow.AddHours(DefaultVerificationTokenExpirationHours);
            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            await TryWriteErrorAsync("registration", null, ex, cancellationToken);
            _logger.LogError(ex, "Error registering user {Email}.", email);
            return new RegisterResponse { Success = false, Error = "Registration failed." };
        }

        try
        {
            var verifyCallbackUrl = BuildVerificationCallbackUrl(
                request.CallbackUrl ?? _emailOptions.VerificationBaseUrl,
                email,
                verificationToken);
            await _passkeyEmailSender.SendVerificationEmailAsync(
                user.Email,
                verificationToken,
                verifyCallbackUrl,
                cancellationToken);
            await TryWriteAuditAsync(
                isNewUser ? "registration.completed" : "registration.verification_resent",
                "success",
                user.Id,
                cancellationToken);

            return new RegisterResponse
            {
                Success = true,
                UserId = user.Id.ToString(),
                Email = user.Email,
                EmailVerificationSent = true,
                Error = isNewUser ? null : "Account already exists. A verification email has been sent."
            };
        }
        catch (Exception ex)
        {
            await TryWriteErrorAsync("registration.verification_email", user.Id, ex, cancellationToken);
            _logger.LogError(
                ex,
                "Verification email could not be sent for account {UserId}; deleting the account as configured.",
                user.Id);

            try
            {
                await using var cleanupTransaction =
                    await _dbContext.Database.BeginTransactionAsync(cancellationToken);
                _dbContext.Users.Remove(user);
                await _dbContext.SaveChangesAsync(cancellationToken);
                await cleanupTransaction.CommitAsync(cancellationToken);
            }
            catch (Exception cleanupException)
            {
                await TryWriteErrorAsync(
                    "registration.email_failure_cleanup",
                    user.Id,
                    cleanupException,
                    cancellationToken);
                _logger.LogError(
                    cleanupException,
                    "Failed to delete account {UserId} after verification email delivery failed.",
                    user.Id);

                return new RegisterResponse
                {
                    Success = false,
                    Email = user.Email,
                    EmailVerificationSent = false,
                    AccountDeleted = false,
                    Error = "The verification email could not be sent and account cleanup failed. Please contact support."
                };
            }

            await TryWriteAuditAsync(
                isNewUser ? "registration.completed" : "registration.verification_resent",
                "account_deleted_email_failed",
                user.Id,
                cancellationToken);

            return new RegisterResponse
            {
                Success = false,
                Email = user.Email,
                EmailVerificationSent = false,
                AccountDeleted = true,
                Error = "The verification email could not be sent, so the account was deleted. Please try again later."
            };
        }
    }

    public async Task<RequestPasskeyResponse> RequestPasskeyAsync(RequestPasskeyRequest request, CancellationToken cancellationToken = default)
    {
        if (!IsValidEmail(request.Email))
        {
            return new RequestPasskeyResponse { Success = false, Error = "A valid email address is required." };
        }

        Guid? userId = null;
        try
        {
            var user = await _dbContext.Users
                .FirstOrDefaultAsync(u => u.Email == request.Email, cancellationToken);

            if (user == null)
            {
                await TryWriteAuditAsync("passkey.request", "not_found", null, cancellationToken);
                return new RequestPasskeyResponse
                {
                    Success = true,
                    Message = "If an account exists for this address, a passkey has been emailed."
                };
            }

            userId = user.Id;
            if (!user.EmailVerified)
            {
                var verificationToken = GenerateVerificationToken();
                user.EmailVerificationToken = verificationToken;
                user.EmailVerificationTokenExpiresAt =
                    DateTimeOffset.UtcNow.AddHours(DefaultVerificationTokenExpirationHours);
                await _dbContext.SaveChangesAsync(cancellationToken);

                var verifyCallbackUrl = BuildVerificationCallbackUrl(
                    _emailOptions.VerificationBaseUrl,
                    user.Email,
                    verificationToken);
                await _passkeyEmailSender.SendVerificationEmailAsync(
                    user.Email,
                    verificationToken,
                    verifyCallbackUrl,
                    cancellationToken);
                await TryWriteAuditAsync(
                    "email_verification.resend",
                    "success",
                    user.Id,
                    cancellationToken);

                return new RequestPasskeyResponse
                {
                    Success = true,
                    RequiresEmailVerification = true,
                    Message = "Your email is not verified. A verification email has been sent. Check your inbox before requesting a passkey."
                };
            }

            var passkey = await _passkeyService.GeneratePasskeyAsync(user.Id, cancellationToken);
            try
            {
                await _passkeyEmailSender.SendPasskeyAsync(user.Email, passkey, cancellationToken);
            }
            catch
            {
                await _passkeyService.InvalidatePasskeyAsync(user.Id, passkey, cancellationToken);
                throw;
            }

            await TryWriteAuditAsync("passkey.request", "success", user.Id, cancellationToken);
            return new RequestPasskeyResponse
            {
                Success = true,
                Message = "If an account exists for this address, a passkey has been emailed."
            };
        }
        catch (Exception ex)
        {
            await TryWriteErrorAsync("passkey.request", userId, ex, cancellationToken);
            _logger.LogError(ex, "Error generating or emailing a passkey.");
            return new RequestPasskeyResponse
            {
                Success = false,
                Error = "Passkey email could not be sent. Please try again later."
            };
        }
    }

    private static bool IsValidEmail(string email)
    {
        return MailAddress.TryCreate(email?.Trim(), out var parsedAddress) &&
            string.Equals(parsedAddress.Address, email.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    private static string GenerateVerificationToken()
    {
        var buffer = new byte[32];
        RandomNumberGenerator.Fill(buffer);
        return Convert.ToBase64String(buffer);
    }

    internal static string BuildVerificationCallbackUrl(string baseUrl, string email, string token)
    {
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var callbackUri) ||
            callbackUri.Scheme is not ("http" or "https"))
        {
            throw new InvalidOperationException(
                "Email:VerificationBaseUrl must be an absolute HTTP or HTTPS URL for the LogAuth verification endpoint.");
        }

        var uriBuilder = new UriBuilder(callbackUri);
        var existingQuery = uriBuilder.Query.TrimStart('?');
        var verificationQuery = $"email={Uri.EscapeDataString(email)}&token={Uri.EscapeDataString(token)}";
        uriBuilder.Query = string.IsNullOrEmpty(existingQuery)
            ? verificationQuery
            : $"{existingQuery}&{verificationQuery}";
        return uriBuilder.Uri.AbsoluteUri;
    }

    public async Task<LoginWithPasskeyResponse> LoginWithPasskeyAsync(LoginWithPasskeyRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Passkey))
        {
            return new LoginWithPasskeyResponse { Success = false, Error = "Email and passkey are required." };
        }

        try
        {
            var user = await _dbContext.Users
                .FirstOrDefaultAsync(u => u.Email == request.Email, cancellationToken);

            if (user == null)
            {
                _logger.LogDebug("Login attempt with passkey for non-existent email {Email}.", request.Email);
                await TryWriteAuditAsync("sign_in.passkey", "not_found", null, cancellationToken);
                return new LoginWithPasskeyResponse { Success = false, Error = "Invalid email or passkey." };
            }

            if (!user.EmailVerified)
            {
                _logger.LogDebug("Login attempt with passkey for unverified email {Email}.", request.Email);
                await TryWriteAuditAsync("sign_in.passkey", "blocked_unverified", user.Id, cancellationToken);
                return new LoginWithPasskeyResponse { Success = false, Error = "Email must be verified before you can sign in. Please verify your email address first." };
            }

            var isValid = await _passkeyService.ValidateAndConsumePasskeyAsync(user.Id, request.Passkey, cancellationToken);

            if (!isValid)
            {
                _logger.LogDebug("Invalid passkey for user {Email}.", request.Email);
                await TryWriteAuditAsync("sign_in.passkey", "invalid_credential", user.Id, cancellationToken);
                return new LoginWithPasskeyResponse { Success = false, Error = "Invalid or expired passkey." };
            }

            var sessionToken = Guid.NewGuid().ToString("N");
            var expiresAt = DateTimeOffset.UtcNow.AddDays(7);

            var session = new Session
            {
                Token = sessionToken,
                UserId = user.Id,
                ExpiresAt = expiresAt
            };

            _dbContext.Sessions.Add(session);
            await _dbContext.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "User {Email} logged in with passkey; session created, expires at {ExpiresAt}.",
                request.Email, expiresAt);
            await TryWriteAuditAsync("sign_in.passkey", "success", user.Id, cancellationToken);

            return new LoginWithPasskeyResponse
            {
                Success = true,
                SessionToken = sessionToken,
                User = new UserProfileDto
                {
                    Id = user.Id.ToString(),
                    Email = user.Email,
                    FullName = user.FullName,
                    AvatarUrl = user.AvatarUrl,
                    EmailVerified = user.EmailVerified,
                    Role = user.Role
                }
            };
        }
        catch (Exception ex)
        {
            await TryWriteErrorAsync("sign_in.passkey", null, ex, cancellationToken);
            _logger.LogError(ex, "Error during passkey login for email {Email}.", request.Email);
            return new LoginWithPasskeyResponse { Success = false, Error = "Login failed." };
        }
    }

    public async Task<VerifyEmailResponse> VerifyEmailAsync(VerifyEmailRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Token))
        {
            return new VerifyEmailResponse { Success = false, Error = "Email and verification token are required." };
        }

        try
        {
            var user = await _dbContext.Users
                .FirstOrDefaultAsync(u => u.Email == request.Email, cancellationToken);

            if (user == null)
            {
                await TryWriteAuditAsync("email_verification", "invalid_account", null, cancellationToken);
                return new VerifyEmailResponse { Success = false, Error = "Invalid email or verification token." };
            }

            if (user.EmailVerified)
            {
                await TryWriteAuditAsync("email_verification", "already_verified", user.Id, cancellationToken);
                return new VerifyEmailResponse { Success = true, Error = null };
            }

            if (string.IsNullOrEmpty(user.EmailVerificationToken) ||
                !string.Equals(user.EmailVerificationToken, request.Token, StringComparison.Ordinal))
            {
                await TryWriteAuditAsync("email_verification", "invalid_token", user.Id, cancellationToken);
                return new VerifyEmailResponse { Success = false, Error = "Invalid verification token." };
            }

            if (user.EmailVerificationTokenExpiresAt == null || user.EmailVerificationTokenExpiresAt <= DateTimeOffset.UtcNow)
            {
                await TryWriteAuditAsync("email_verification", "expired_token", user.Id, cancellationToken);
                return new VerifyEmailResponse { Success = false, Error = "Verification token has expired. Please request a new one." };
            }

            user.EmailVerified = true;
            user.EmailVerificationToken = null;
            user.EmailVerificationTokenExpiresAt = null;
            await _dbContext.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Email verified for user {Email} (ID {UserId}).", request.Email, user.Id);
            await TryWriteAuditAsync("email_verification", "success", user.Id, cancellationToken);

            return new VerifyEmailResponse { Success = true };
        }
        catch (Exception ex)
        {
            await TryWriteErrorAsync("email_verification", null, ex, cancellationToken);
            _logger.LogError(ex, "Error verifying email for {Email}.", request.Email);
            return new VerifyEmailResponse { Success = false, Error = "Email verification failed." };
        }
    }

    private async Task TryWriteAuditAsync(
        string eventType,
        string outcome,
        Guid? userId,
        CancellationToken cancellationToken)
    {
        try
        {
            await _databaseAuthEventLogger.WriteAuditAsync(eventType, outcome, userId, cancellationToken);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Failed to persist database audit event {EventType}.", eventType);
        }
    }

    private async Task TryWriteErrorAsync(
        string operation,
        Guid? userId,
        Exception exception,
        CancellationToken cancellationToken)
    {
        try
        {
            await _databaseAuthEventLogger.WriteErrorAsync(operation, userId, exception, cancellationToken);
        }
        catch (Exception persistenceException)
        {
            _logger.LogError(
                persistenceException,
                "Failed to persist database error event for operation {Operation}.",
                operation);
        }
    }
}
