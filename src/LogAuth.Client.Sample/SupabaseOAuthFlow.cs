using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;

namespace LogAuth.Client.Sample;

public static class SupabaseOAuthFlow
{
    public static bool IsSupportedProvider(string provider) =>
        string.Equals(provider, "google", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(provider, "facebook", StringComparison.OrdinalIgnoreCase);

    public static string CreateCodeVerifier() =>
        WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

    public static string CreateCodeChallenge(string codeVerifier) =>
        WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(codeVerifier)));

    public static Uri BuildAuthorizationUri(
        SupabaseOAuthOptions options,
        string provider,
        string codeChallenge)
    {
        if (!IsSupportedProvider(provider))
        {
            throw new ArgumentException("Only Google and Facebook OAuth providers are supported.", nameof(provider));
        }

        var supabaseUri = GetProjectUri(options.Url);

        if (!Uri.TryCreate(options.CallbackUrl, UriKind.Absolute, out var callbackUri) ||
            callbackUri.Scheme is not ("http" or "https"))
        {
            throw new InvalidOperationException("Supabase:CallbackUrl must be an absolute HTTP or HTTPS app callback URL.");
        }

        var authorizeUri = new Uri(supabaseUri, "/auth/v1/authorize");
        var query = new Dictionary<string, string?>
        {
            ["provider"] = provider.ToLowerInvariant(),
            ["redirect_to"] = callbackUri.AbsoluteUri,
            ["code_challenge"] = codeChallenge,
            ["code_challenge_method"] = "s256"
        };
        return new Uri(QueryHelpers.AddQueryString(authorizeUri.ToString(), query));
    }

    public static Uri GetProjectUri(string supabaseUrl)
    {
        if (!Uri.TryCreate(supabaseUrl, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps ||
            !string.IsNullOrEmpty(uri.Query) ||
            !string.IsNullOrEmpty(uri.Fragment))
        {
            throw new InvalidOperationException("Supabase:Url must be an absolute HTTPS project or REST API URL.");
        }

        var path = uri.AbsolutePath.TrimEnd('/');
        if (path.Length > 0 && !path.Equals("/rest/v1", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Supabase:Url must be a project URL or end with /rest/v1.");
        }

        return new UriBuilder(uri)
        {
            Path = "/",
            Query = string.Empty,
            Fragment = string.Empty
        }.Uri;
    }
}
