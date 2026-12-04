using LogAuth.Client.Data;
using LogAuth.Client.DTOs;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LogAuth.Client.Tests;

public class EmailVerificationTests
{
    [Fact]
    public void VerifyEmailRequest_WithValidData_ShouldHaveEmailAndToken()
    {
        // Arrange & Act
        var request = new VerifyEmailRequest
        {
            Email = "user@example.com",
            Token = "abc123token"
        };

        // Assert
        Assert.Equal("user@example.com", request.Email);
        Assert.Equal("abc123token", request.Token);
    }

    [Fact]
    public void VerifyEmailRequest_Default_ShouldHaveEmptyValues()
    {
        // Arrange & Act
        var request = new VerifyEmailRequest();

        // Assert
        Assert.Equal(string.Empty, request.Email);
        Assert.Equal(string.Empty, request.Token);
    }

    [Fact]
    public void VerifyEmailResponse_Success_ShouldHaveSuccessTrueAndNoError()
    {
        // Arrange & Act
        var response = new VerifyEmailResponse { Success = true };

        // Assert
        Assert.True(response.Success);
        Assert.Null(response.Error);
    }

    [Fact]
    public void VerifyEmailResponse_Failure_ShouldHaveSuccessFalseAndErrorSet()
    {
        // Arrange & Act
        var response = new VerifyEmailResponse { Success = false, Error = "Invalid token." };

        // Assert
        Assert.False(response.Success);
        Assert.Equal("Invalid token.", response.Error);
    }

    [Fact]
    public void RegisterRequest_WithCallbackUrl_ShouldStoreCallbackUrl()
    {
        // Arrange & Act
        var request = new RegisterRequest
        {
            Email = "user@example.com",
            FullName = "Test User",
            CallbackUrl = "https://app.example.com/verify-email"
        };

        // Assert
        Assert.Equal("user@example.com", request.Email);
        Assert.Equal("Test User", request.FullName);
        Assert.Equal("https://app.example.com/verify-email", request.CallbackUrl);
    }

    [Fact]
    public void RegisterRequest_WithoutCallbackUrl_ShouldHaveNullCallbackUrl()
    {
        // Arrange & Act
        var request = new RegisterRequest { Email = "user@example.com" };

        // Assert
        Assert.Null(request.CallbackUrl);
    }

    [Fact]
    public void DefaultVerificationTokenExpirationHours_ShouldBe24()
    {
        // Assert
        Assert.Equal(24, RegistrationService.DefaultVerificationTokenExpirationHours);
    }

    [Fact]
    public void EmailVerificationMigration_ShouldBeDiscovered()
    {
        var options = new DbContextOptionsBuilder<AuthDbContext>()
            .UseNpgsql("Host=localhost;Database=logauth_tests;Username=postgres;Password=unused")
            .Options;
        using var dbContext = new AuthDbContext(options);

        Assert.Contains(
            "20261127000000_AddEmailVerificationColumns",
            dbContext.Database.GetMigrations());
        Assert.Contains(
            "20261127163400_AddDatabaseAuthLogs",
            dbContext.Database.GetMigrations());
    }
}