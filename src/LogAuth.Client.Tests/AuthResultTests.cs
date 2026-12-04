using LogAuth.Client.Models;
using Xunit;

namespace LogAuth.Client.Tests;

public class AuthResultTests
{
    [Fact]
    public void AuthResult_Valid_ShouldHaveIsValidTrueAndUserNotNull()
    {
        // Arrange & Act
        var result = new AuthResult
        {
            IsValid = true,
            User = new UserProfile
            {
                UserId = "123",
                Email = "user@example.com",
                Role = "user"
            }
        };

        // Assert
        Assert.True(result.IsValid);
        Assert.NotNull(result.User);
        Assert.Equal("user@example.com", result.User.Email);
        Assert.Equal("user", result.User.Role);
    }

    [Fact]
    public void AuthResult_Invalid_ShouldHaveIsValidFalseAndErrorSet()
    {
        // Arrange & Act
        var result = new AuthResult
        {
            IsValid = false,
            Error = "Session expired"
        };

        // Assert
        Assert.False(result.IsValid);
        Assert.Null(result.User);
        Assert.Equal("Session expired", result.Error);
    }
}