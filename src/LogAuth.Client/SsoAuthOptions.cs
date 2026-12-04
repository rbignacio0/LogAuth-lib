using Microsoft.AspNetCore.Authentication;

namespace LogAuth.Client;

/// <summary>
/// Configuration options for the LogAuth.Client SSO authentication library.
/// </summary>
public class SsoAuthOptions : AuthenticationSchemeOptions
{
    /// <summary>
    /// Default authentication scheme name used by the library.
    /// </summary>
    public const string DefaultScheme = "LogAuth.Client";

    /// <summary>
    /// Base URL of the central authentication server (Node.js + Better Auth).
    /// Example: "http://localhost:3000"
    /// </summary>
    public string AuthServerBaseUrl { get; set; } = string.Empty;

    /// <summary>
    /// Name of the session cookie issued by the auth server.
    /// </summary>
    public string CookieName { get; set; } = "LogAuth.Client";

    /// <summary>
    /// When the remaining session lifespan falls below this threshold (in minutes),
    /// the handler may signal the client to refresh the session.
    /// Default: 720 minutes (12 hours).
    /// </summary>
    public int SlidingExpirationThresholdMinutes { get; set; } = 720;

    /// <summary>
    /// Whether to automatically attempt session refresh when approaching expiration.
    /// Default: false.
    /// </summary>
    public bool EnableSlidingExpiration { get; set; } = false;

    /// <summary>
    /// Claim type used for the user's role. Defaults to ClaimTypes.Role.
    /// </summary>
    public string RoleClaimType { get; set; } = System.Security.Claims.ClaimTypes.Role;

    /// <summary>
    /// Claim type used for the user's name (email). Defaults to ClaimTypes.Name.
    /// </summary>
    public string NameClaimType { get; set; } = System.Security.Claims.ClaimTypes.Name;
}