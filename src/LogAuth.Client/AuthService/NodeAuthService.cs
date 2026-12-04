using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using LogAuth.Client.DTOs;
using LogAuth.Client.Exceptions;
using LogAuth.Client.Models;

namespace LogAuth.Client.AuthService;

/// <summary>
/// HTTP-based implementation of <see cref="IAuthService"/> that calls the central
/// Node.js + Better Auth authentication server to validate session tokens.
/// </summary>
public class NodeAuthService : IAuthService
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<NodeAuthService> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="NodeAuthService"/> class.
    /// </summary>
    /// <param name="httpClient">The HTTP client configured with the auth server base address.</param>
    /// <param name="logger">The logger for structured logging.</param>
    public NodeAuthService(HttpClient httpClient, ILogger<NodeAuthService> logger)
    {
        _httpClient = httpClient;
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
            var request = new SessionValidateRequest { Token = token };

            _logger.LogDebug("Validating session token with auth server: {TokenLength} characters", token.Length);

            var response = await _httpClient.PostAsJsonAsync("/api/v1/auth/validate-session", request, cancellationToken);

            if (response.StatusCode == HttpStatusCode.Unauthorized || response.StatusCode == HttpStatusCode.Forbidden)
            {
                _logger.LogDebug("Session token validation returned {StatusCode}. Session is invalid.", response.StatusCode);
                return new AuthResult { IsValid = false, Error = "Session is invalid or expired." };
            }

            response.EnsureSuccessStatusCode();

            var result = await response.Content.ReadFromJsonAsync<SessionValidateResponse>(cancellationToken: cancellationToken);

            if (result == null || !result.IsValid)
            {
                _logger.LogDebug("Session validation response indicates invalid session.");
                return new AuthResult { IsValid = false, Error = "Session validation failed." };
            }

            var userProfile = new UserProfile
            {
                UserId = result.User?.Id ?? string.Empty,
                Email = result.User?.Email ?? string.Empty,
                FullName = result.User?.FullName,
                AvatarUrl = result.User?.AvatarUrl,
                EmailVerified = result.User?.EmailVerified ?? false,
                Role = result.User?.Role
            };

            _logger.LogInformation("Session validated successfully for user: {Email}, Role: {Role}", userProfile.Email, userProfile.Role);

            return new AuthResult
            {
                IsValid = true,
                User = userProfile,
                ExpiresAt = result.ExpiresAt
            };
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "HTTP request failed while validating session token.");
            return new AuthResult { IsValid = false, Error = "Authentication service is unavailable." };
        }
        catch (TaskCanceledException ex) when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "Session validation was cancelled.");
            return new AuthResult { IsValid = false, Error = "Session validation was cancelled." };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error while validating session token.");
            return new AuthResult { IsValid = false, Error = "An unexpected error occurred during session validation." };
        }
    }
}