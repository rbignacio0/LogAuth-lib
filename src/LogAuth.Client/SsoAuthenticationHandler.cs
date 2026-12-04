using System.Security.Claims;
using System.Text.Encodings.Web;
using LogAuth.Client.Data;
using LogAuth.Client.Exceptions;
using LogAuth.Client.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LogAuth.Client;

/// <summary>
/// Custom ASP.NET Core authentication handler that validates SSO session cookies
/// against PostgreSQL using EF Core.
/// On successful validation, constructs a ClaimsPrincipal with the user's email as
/// ClaimTypes.Name and their role as ClaimTypes.Role.
/// </summary>
public class SsoAuthenticationHandler : AuthenticationHandler<SsoAuthOptions>
{
    private readonly ISessionValidationService _sessionValidationService;
    private readonly ILogger<SsoAuthenticationHandler> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="SsoAuthenticationHandler"/> class.
    /// </summary>
    /// <param name="options">The SSO authentication options.</param>
    /// <param name="logger">The logger for the handler.</param>
    /// <param name="encoder">The URL encoder.</param>
    /// <param name="clock">The system clock.</param>
    /// <param name="sessionValidationService">The session validation service used to validate session tokens against PostgreSQL.</param>
    public SsoAuthenticationHandler(
        IOptionsMonitor<SsoAuthOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        ISystemClock clock,
        ISessionValidationService sessionValidationService)
        : base(options, logger, encoder, clock)
    {
        _sessionValidationService = sessionValidationService;
        _logger = logger.CreateLogger<SsoAuthenticationHandler>();
    }

    /// <inheritdoc/>
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        // Read the session cookie from the request
        if (!Request.Cookies.TryGetValue(Options.CookieName, out var token))
        {
            _logger.LogDebug("No {CookieName} cookie found in request.", Options.CookieName);
            return AuthenticateResult.NoResult();
        }

        if (string.IsNullOrWhiteSpace(token))
        {
            _logger.LogDebug("{CookieName} cookie is empty.", Options.CookieName);
            return AuthenticateResult.NoResult();
        }

        // Validate the session token against PostgreSQL
        var authResult = await _sessionValidationService.ValidateSessionAsync(token);

        if (!authResult.IsValid || authResult.User == null)
        {
            _logger.LogDebug("Session validation failed: {Error}", authResult.Error ?? "Unknown error");
            return AuthenticateResult.Fail(new SsoAuthenticationException(authResult.Error ?? "Session validation failed."));
        }

        // Check sliding expiration threshold if enabled
        if (Options.EnableSlidingExpiration && authResult.ExpiresAt.HasValue)
        {
            var remainingMinutes = (authResult.ExpiresAt.Value - DateTimeOffset.UtcNow).TotalMinutes;
            if (remainingMinutes < Options.SlidingExpirationThresholdMinutes)
            {
                _logger.LogDebug(
                    "Session for {Email} expires in {RemainingMinutes} minutes, below threshold of {ThresholdMinutes}.",
                    authResult.User.Email, remainingMinutes, Options.SlidingExpirationThresholdMinutes);
            }
        }

        // Construct claims: email as Name, role as Role
        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, authResult.User.UserId),
            new Claim(Options.NameClaimType, authResult.User.Email),
            new Claim(ClaimTypes.Email, authResult.User.Email),
        };

        if (!string.IsNullOrEmpty(authResult.User.FullName))
        {
            claims.Add(new Claim("full_name", authResult.User.FullName));
        }

        if (!string.IsNullOrEmpty(authResult.User.AvatarUrl))
        {
            claims.Add(new Claim("avatar_url", authResult.User.AvatarUrl));
        }

        if (authResult.User.EmailVerified)
        {
            claims.Add(new Claim("email_verified", "true"));
        }

        if (!string.IsNullOrEmpty(authResult.User.Role))
        {
            claims.Add(new Claim(Options.RoleClaimType, authResult.User.Role));
        }

        var identity = new ClaimsIdentity(claims, Scheme.Name);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, Scheme.Name);

        _logger.LogInformation(
            "Authentication successful for user: {Email}, Role: {Role}",
            authResult.User.Email, authResult.User.Role ?? "user");

        return AuthenticateResult.Success(ticket);
    }
}