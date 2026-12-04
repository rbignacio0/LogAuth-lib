using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using LogAuth.Client.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LogAuth.Client.Sample;

public sealed class SupabaseOAuthService
{
    private readonly HttpClient _httpClient;
    private readonly AuthDbContext _dbContext;
    private readonly IDatabaseAuthEventLogger _databaseAuthEventLogger;
    private readonly SupabaseOAuthOptions _options;
    private readonly ILogger<SupabaseOAuthService> _logger;

    public SupabaseOAuthService(
        HttpClient httpClient,
        AuthDbContext dbContext,
        IDatabaseAuthEventLogger databaseAuthEventLogger,
        IOptions<SupabaseOAuthOptions> options,
        ILogger<SupabaseOAuthService> logger)
    {
        _httpClient = httpClient;
        _dbContext = dbContext;
        _databaseAuthEventLogger = databaseAuthEventLogger;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<string> ExchangeCodeAndCreateSessionAsync(
        string provider,
        string code,
        string codeVerifier,
        CancellationToken cancellationToken = default)
    {
        if (!SupabaseOAuthFlow.IsSupportedProvider(provider))
        {
            throw new InvalidOperationException("Unsupported social sign-in provider.");
        }

        if (string.IsNullOrWhiteSpace(_options.AnonKey))
        {
            throw new InvalidOperationException("Supabase:AnonKey is not configured.");
        }

        var projectUri = SupabaseOAuthFlow.GetProjectUri(_options.Url);
        var tokenUri = new Uri(projectUri, "auth/v1/token?grant_type=pkce");
        using var tokenRequest = new HttpRequestMessage(HttpMethod.Post, tokenUri);
        tokenRequest.Headers.Add("apikey", _options.AnonKey);
        tokenRequest.Content = JsonContent.Create(new
        {
            auth_code = code,
            code_verifier = codeVerifier
        });

        using var tokenResponse = await _httpClient.SendAsync(tokenRequest, cancellationToken);
        if (!tokenResponse.IsSuccessStatusCode)
        {
            throw new InvalidOperationException("Supabase rejected the OAuth code exchange.");
        }

        var token = await tokenResponse.Content.ReadFromJsonAsync<SupabaseTokenResponse>(
            cancellationToken: cancellationToken);
        if (token is null || string.IsNullOrWhiteSpace(token.AccessToken))
        {
            throw new InvalidOperationException("Supabase returned an invalid OAuth token response.");
        }

        var userUri = new Uri(projectUri, "auth/v1/user");
        using var userRequest = new HttpRequestMessage(HttpMethod.Get, userUri);
        userRequest.Headers.Add("apikey", _options.AnonKey);
        userRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);

        using var userResponse = await _httpClient.SendAsync(userRequest, cancellationToken);
        if (!userResponse.IsSuccessStatusCode)
        {
            throw new InvalidOperationException("Supabase could not validate the authenticated user.");
        }

        var externalUser = await userResponse.Content.ReadFromJsonAsync<SupabaseUser>(
            cancellationToken: cancellationToken);
        if (externalUser is null ||
            externalUser.Id == Guid.Empty ||
            string.IsNullOrWhiteSpace(externalUser.Email) ||
            externalUser.EmailConfirmedAt is null)
        {
            throw new InvalidOperationException("The Supabase account does not have a confirmed email address.");
        }

        return await CreateLocalSessionAsync(provider, externalUser, cancellationToken);
    }

    private async Task<string> CreateLocalSessionAsync(
        string provider,
        SupabaseUser externalUser,
        CancellationToken cancellationToken)
    {
        var email = externalUser.Email!.Trim();
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        var providerName = $"supabase:{provider.ToLowerInvariant()}";
        var account = await _dbContext.OAuthAccounts
            .Include(link => link.User)
            .FirstOrDefaultAsync(
                link => link.Provider == providerName &&
                        link.ProviderAccountId == externalUser.Id.ToString(),
                cancellationToken);

        User user;
        if (account is not null)
        {
            user = account.User;
        }
        else
        {
            user = await _dbContext.Users
                .FirstOrDefaultAsync(
                    existing => existing.Email.ToLower() == email.ToLower(),
                    cancellationToken) ?? new User
                {
                    Id = Guid.NewGuid(),
                    Email = email,
                    Role = "user",
                    CreatedAt = DateTimeOffset.UtcNow
                };

            if (_dbContext.Entry(user).State == EntityState.Detached)
            {
                _dbContext.Users.Add(user);
            }

            user.EmailVerified = true;
            user.FullName = GetMetadataValue(externalUser.UserMetadata, "full_name")
                ?? GetMetadataValue(externalUser.UserMetadata, "name")
                ?? user.FullName;
            user.AvatarUrl = GetMetadataValue(externalUser.UserMetadata, "avatar_url")
                ?? GetMetadataValue(externalUser.UserMetadata, "picture")
                ?? user.AvatarUrl;

            _dbContext.OAuthAccounts.Add(new OAuthAccount
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                Provider = providerName,
                ProviderAccountId = externalUser.Id.ToString(),
                CreatedAt = DateTimeOffset.UtcNow
            });
        }

        user.EmailVerified = true;
        var sessionToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        _dbContext.Sessions.Add(new Session
        {
            Token = sessionToken,
            UserId = user.Id,
            ExpiresAt = DateTimeOffset.UtcNow.AddDays(7)
        });
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        try
        {
            await _databaseAuthEventLogger.WriteAuditAsync(
                $"sign_in.{providerName}",
                "success",
                user.Id,
                cancellationToken);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Failed to persist Supabase sign-in audit event.");
        }

        return sessionToken;
    }

    private static string? GetMetadataValue(
        Dictionary<string, JsonElement>? metadata,
        string key)
    {
        if (metadata is null ||
            !metadata.TryGetValue(key, out var value) ||
            value.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        return value.GetString();
    }

    private sealed class SupabaseTokenResponse
    {
        [JsonPropertyName("access_token")]
        public string AccessToken { get; set; } = string.Empty;
    }

    private sealed class SupabaseUser
    {
        [JsonPropertyName("id")]
        public Guid Id { get; set; }

        [JsonPropertyName("email")]
        public string? Email { get; set; }

        [JsonPropertyName("email_confirmed_at")]
        public DateTimeOffset? EmailConfirmedAt { get; set; }

        [JsonPropertyName("user_metadata")]
        public Dictionary<string, JsonElement>? UserMetadata { get; set; }
    }
}
