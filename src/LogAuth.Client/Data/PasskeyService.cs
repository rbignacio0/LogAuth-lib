using System.Security.Cryptography;
using LogAuth.Client.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LogAuth.Client.Data;

/// <summary>
/// Implementation of <see cref="IPasskeyService"/> that generates and validates
/// 6-digit numeric passkeys stored in PostgreSQL.
/// </summary>
public class PasskeyService : IPasskeyService
{
    private readonly AuthDbContext _dbContext;
    private readonly ILogger<PasskeyService> _logger;

    /// <summary>
    /// Default passkey expiration window in minutes (10 minutes).
    /// </summary>
    public const int DefaultExpirationMinutes = 10;

    /// <summary>
    /// Initializes a new instance of the <see cref="PasskeyService"/> class.
    /// </summary>
    /// <param name="dbContext">The authentication database context.</param>
    /// <param name="logger">The logger for structured logging.</param>
    public PasskeyService(AuthDbContext dbContext, ILogger<PasskeyService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task<string> GeneratePasskeyAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        // Generate a cryptographically secure 6-digit passkey
        var code = GenerateSixDigitCode();

        var expiresAt = DateTimeOffset.UtcNow.AddMinutes(DefaultExpirationMinutes);

        var passkey = new Passkey
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Code = code,
            ExpiresAt = expiresAt,
            Used = false,
            CreatedAt = DateTimeOffset.UtcNow
        };

        _dbContext.Passkeys.Add(passkey);
        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Generated passkey for user {UserId}, expires at {ExpiresAt}",
            userId, expiresAt);

        return code;
    }

    /// <inheritdoc/>
    public async Task<bool> ValidateAndConsumePasskeyAsync(Guid userId, string code, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Length != 6)
        {
            _logger.LogWarning("Invalid passkey format for user {UserId}.", userId);
            return false;
        }

        try
        {
            await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

            try
            {
                var passkey = await _dbContext.Passkeys
                    .FirstOrDefaultAsync(p => p.UserId == userId && p.Code == code, cancellationToken);

                if (passkey == null)
                {
                    _logger.LogDebug("Passkey not found for user {UserId}.", userId);
                    await transaction.CommitAsync(cancellationToken);
                    return false;
                }

                if (!passkey.IsValid)
                {
                    _logger.LogDebug("Passkey is invalid for user {UserId}: used={Used}, expired={Expired}.",
                        userId, passkey.Used, passkey.ExpiresAt <= DateTimeOffset.UtcNow);
                    await transaction.CommitAsync(cancellationToken);
                    return false;
                }

                // Mark as used (consume the passkey)
                passkey.Used = true;
                await _dbContext.SaveChangesAsync(cancellationToken);

                await transaction.CommitAsync(cancellationToken);

                _logger.LogInformation(
                    "Passkey validated and consumed for user {UserId}.",
                    userId);

                return true;
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                throw;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Database error while validating passkey for user {UserId}.", userId);
            return false;
        }
    }

    /// <inheritdoc/>
    public async Task InvalidatePasskeyAsync(Guid userId, string code, CancellationToken cancellationToken = default)
    {
        var passkey = await _dbContext.Passkeys
            .Where(p => p.UserId == userId && p.Code == code && !p.Used)
            .OrderByDescending(p => p.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (passkey is null)
        {
            return;
        }

        passkey.Used = true;
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    private static string GenerateSixDigitCode()
    {
        var buffer = new byte[4];
        RandomNumberGenerator.Fill(buffer);
        var value = BitConverter.ToUInt32(buffer, 0) % 1_000_000;
        return value.ToString("D6");
    }
}