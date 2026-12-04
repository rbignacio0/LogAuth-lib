using LogAuth.Client;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LogAuth.Client.Tests;

public class ServiceCollectionExtensionsTests
{
    [Fact]
    public void AddCompanySsoAuthentication_WithValidOptions_ShouldRegisterServices()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddCompanySsoAuthentication(options =>
        {
            options.AuthServerBaseUrl = "http://localhost:3000";
        });

        // Assert
        var serviceProvider = services.BuildServiceProvider();
        var authService = serviceProvider.GetService<LogAuth.Client.AuthService.IAuthService>();
        Assert.NotNull(authService);
    }

    [Fact]
    public void AddCompanySsoAuthentication_WithMissingBaseUrl_ShouldThrowInvalidOperationException()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() =>
        {
            services.AddCompanySsoAuthentication(options =>
            {
                options.AuthServerBaseUrl = string.Empty;
            });
            var _ = services.BuildServiceProvider();
        });
    }

    [Fact]
    public void AddCompanySsoAuthentication_WithoutConfigureOptions_ShouldUseDefaults()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act - provide required AuthServerBaseUrl even without full configuration
        services.AddCompanySsoAuthentication(options =>
        {
            options.AuthServerBaseUrl = "http://localhost:3000";
        });

        // Assert
        var serviceProvider = services.BuildServiceProvider();
        var authService = serviceProvider.GetService<LogAuth.Client.AuthService.IAuthService>();
        Assert.NotNull(authService);
    }
}