using LogAuth.Client.Exceptions;
using LogAuth.Client.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LogAuth.Client.Data;

/// <summary>
/// Validates SSO sessions directly against PostgreSQL using EF Core.
/// Uses transactions for data consistency and checks session expiration.
/// </summary>
public class PostgresSessionValidationService : ISessionValidationService
{
    private readonly AuthDbContext _dbContext;
    private readonly ILogger<PostgresSessionValidationService> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="PostgresSessionValidationService"/> class.
    /// </summary>
    /// <param name="dbContext">The authentication database context.</param>
    /// <param name="logger">The logger for structured logging.</param>
    public PostgresSessionValidationService(AuthDbContext dbContext, ILogger<PostgresSessionValidationService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task<AuthResult> ValidateSessionAsync(string token, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            _logger.LogWarning("Session token is null or empty.");
            return new AuthResult { IsValid = false, Error = "Session token is required." };
        }

        try
        {
            // Use a transaction to ensure consistent reads
            await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

            try
            {
                // Find the session and include the user in a single query
                var session = await _dbContext.Sessions
                    .Include(s => s.User)
                    .FirstOrDefaultAsync(s => s.Token == token, cancellationToken);

                if (session == null)
                {
                    _logger.LogDebug("Session token not found in database.");
                    await transaction.CommitAsync(cancellationToken);
                    return new AuthResult { IsValid = false, Error = "Session is invalid or expired." };
                }

                // Check if session is expired
                if (session.ExpiresAt <= DateTimeOffset.UtcNow)
                {
                    _logger.LogDebug("Session token has expired at {ExpiresAt}.", session.ExpiresAt);
                    await transaction.CommitAsync(cancellationToken);
                    return new AuthResult { IsValid = false, Error = "Session has expired." };
                }

                var user = session.User;
                if (user == null)
                {
                    _logger.LogWarning("Session {Token} references a missing user.", token);
                    await transaction.CommitAsync(cancellationToken);
                    return new AuthResult { IsValid = false, Error = "Session user not found." };
                }

                _logger.LogInformation(
                    "Session validated successfully for user: {Email}, Role: {Role}",
                    user.Email, user.Role);

                await transaction.CommitAsync(cancellationToken);

                return new AuthResult
                {
                    IsValid = true,
                    User = new UserProfile
                    {
                        UserId = user.Id.ToString(),
                        Email = user.Email,
                        FullName = user.FullName,
                        AvatarUrl = user.AvatarUrl,
                        EmailVerified = user.EmailVerified,
                        Role = user.Role
                    },
                    ExpiresAt = session.ExpiresAt
                };
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                throw;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Database error while validating session token.");
            return new AuthResult { IsValid = false, Error = "Database error during session validation." };
        }
    }
}