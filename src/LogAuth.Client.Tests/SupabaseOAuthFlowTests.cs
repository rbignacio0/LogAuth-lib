using System.Security.Cryptography;
using System.Text;
using LogAuth.Client.Sample;
using Microsoft.AspNetCore.WebUtilities;
using Xunit;

namespace LogAuth.Client.Tests;

public class SupabaseOAuthFlowTests
{
    [Theory]
    [InlineData("google")]
    [InlineData("FACEBOOK")]
    public void IsSupportedProvider_AcceptsGoogleAndFacebook(string provider)
    {
        Assert.True(SupabaseOAuthFlow.IsSupportedProvider(provider));
    }

    [Theory]
    [InlineData("apple")]
    [InlineData("")]
    public void IsSupportedProvider_RejectsOtherProviders(string provider)
    {
        Assert.False(SupabaseOAuthFlow.IsSupportedProvider(provider));
    }

    [Fact]
    public void CreateCodeVerifierAndChallenge_ProducesPkceValues()
    {
        var verifier = SupabaseOAuthFlow.CreateCodeVerifier();
        var challenge = SupabaseOAuthFlow.CreateCodeChallenge(verifier);

        Assert.Equal(43, verifier.Length);
        Assert.Equal(
            WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))),
            challenge);
    }

    [Fact]
    public void BuildAuthorizationUri_IncludesProviderCallbackAndPkceChallenge()
    {
        var options = new SupabaseOAuthOptions
        {
            Url = "https://example.supabase.co/rest/v1/",
            CallbackUrl = "http://logauth-lib.localhost:8085/auth/callback"
        };

        var uri = SupabaseOAuthFlow.BuildAuthorizationUri(options, "Google", "test-challenge");
        var query = QueryHelpers.ParseQuery(uri.Query);

        Assert.Equal("https://example.supabase.co/auth/v1/authorize", uri.GetLeftPart(UriPartial.Path));
        Assert.Equal("google", query["provider"]);
        Assert.Equal("http://logauth-lib.localhost:8085/auth/callback", query["redirect_to"]);
        Assert.Equal("test-challenge", query["code_challenge"]);
        Assert.Equal("s256", query["code_challenge_method"]);
    }

    [Fact]
    public void GetProjectUri_ConvertsRestApiUrlToProjectRoot()
    {
        var uri = SupabaseOAuthFlow.GetProjectUri("https://example.supabase.co/rest/v1/");

        Assert.Equal("https://example.supabase.co/", uri.AbsoluteUri);
    }

    [Fact]
    public void GetProjectUri_AcceptsProjectRootUrl()
    {
        var uri = SupabaseOAuthFlow.GetProjectUri("https://example.supabase.co");

        Assert.Equal("https://example.supabase.co/", uri.AbsoluteUri);
    }

    [Fact]
    public void BuildAuthorizationUri_RejectsUnsupportedProvider()
    {
        var options = new SupabaseOAuthOptions
        {
            Url = "https://example.supabase.co",
            CallbackUrl = "http://localhost:8085/auth/callback"
        };

        Assert.Throws<ArgumentException>(() =>
            SupabaseOAuthFlow.BuildAuthorizationUri(options, "apple", "challenge"));
    }

    [Theory]
    [InlineData("http://example.supabase.co")]
    [InlineData("not-a-url")]
    [InlineData("https://example.supabase.co/functions/v1")]
    public void BuildAuthorizationUri_RequiresHttpsSupabaseUrl(string supabaseUrl)
    {
        var options = new SupabaseOAuthOptions
        {
            Url = supabaseUrl,
            CallbackUrl = "http://localhost:8085/auth/callback"
        };

        Assert.Throws<InvalidOperationException>(() =>
            SupabaseOAuthFlow.BuildAuthorizationUri(options, "google", "challenge"));
    }
}
