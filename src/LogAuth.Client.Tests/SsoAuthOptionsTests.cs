using LogAuth.Client;
using Xunit;

namespace LogAuth.Client.Tests;

public class SsoAuthOptionsTests
{
    [Fact]
    public void DefaultScheme_ShouldBeCompanyAuthClient()
    {
        // Arrange & Act
        var scheme = SsoAuthOptions.DefaultScheme;

        // Assert
        Assert.Equal("LogAuth.Client", scheme);
    }

    [Fact]
    public void SsoAuthOptions_DefaultValues_ShouldBeSetCorrectly()
    {
        // Arrange & Act
        var options = new SsoAuthOptions();

        // Assert
        Assert.Equal("LogAuth.Client", options.CookieName);
        Assert.Equal(720, options.SlidingExpirationThresholdMinutes);
        Assert.False(options.EnableSlidingExpiration);
        Assert.Equal(System.Security.Claims.ClaimTypes.Role, options.RoleClaimType);
        Assert.Equal(System.Security.Claims.ClaimTypes.Name, options.NameClaimType);
        Assert.Equal(string.Empty, options.AuthServerBaseUrl);
    }

    [Fact]
    public void SsoAuthOptions_CustomConfiguration_ShouldApplyCorrectly()
    {
        // Arrange & Act
        var options = new SsoAuthOptions
        {
            AuthServerBaseUrl = "https://auth.company.example.com",
            CookieName = "MySessionCookie",
            EnableSlidingExpiration = true,
            SlidingExpirationThresholdMinutes = 30,
            RoleClaimType = "custom_role",
            NameClaimType = "custom_name"
        };

        // Assert
        Assert.Equal("https://auth.company.example.com", options.AuthServerBaseUrl);
        Assert.Equal("MySessionCookie", options.CookieName);
        Assert.True(options.EnableSlidingExpiration);
        Assert.Equal(30, options.SlidingExpirationThresholdMinutes);
        Assert.Equal("custom_role", options.RoleClaimType);
        Assert.Equal("custom_name", options.NameClaimType);
    }
}