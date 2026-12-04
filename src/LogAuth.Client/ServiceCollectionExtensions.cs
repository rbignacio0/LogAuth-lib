using LogAuth.Client.AuthService;
using LogAuth.Client.Data;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LogAuth.Client;

/// <summary>
/// Extension methods for registering the LogAuth.Client authentication services
/// in the ASP.NET Core dependency injection container.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Adds the LogAuth.Client SSO authentication services to the specified <see cref="IServiceCollection"/>.
    /// </summary>
    /// <param name="services">The <see cref="IServiceCollection"/> to add services to.</param>
    /// <param name="configureOptions">An optional action to configure the <see cref="SsoAuthOptions"/>.</param>
    /// <returns>The <see cref="IServiceCollection"/> so that additional calls can be chained.</returns>
    public static IServiceCollection AddCompanySsoAuthentication(
        this IServiceCollection services,
        Action<SsoAuthOptions>? configureOptions = null)
    {
        if (services == null)
        {
            throw new ArgumentNullException(nameof(services));
        }

        var options = new SsoAuthOptions();
        configureOptions?.Invoke(options);

        if (string.IsNullOrWhiteSpace(options.AuthServerBaseUrl))
        {
            throw new InvalidOperationException(
                "AuthServerBaseUrl must be configured. Call AddCompanySsoAuthentication(options => options.AuthServerBaseUrl = \"...\");");
        }

        // Register the HTTP client for calling the central auth server (optional fallback)
        services.AddHttpClient<IAuthService, NodeAuthService>(client =>
        {
            client.BaseAddress = new Uri(options.AuthServerBaseUrl);
            client.DefaultRequestHeaders.Add("Accept", "application/json");
        });

        // Register the PostgreSQL DbContext for direct session validation
        services.AddDbContext<AuthDbContext>((serviceProvider, dbOptions) =>
        {
            dbOptions.UseNpgsql(PostgresConnection.GetConnectionString());
        });

        services.AddOptions<PasskeyEmailOptions>();
        services.AddOptions<AuthDatabaseLoggingOptions>()
            .BindConfiguration("DatabaseLogging")
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddScoped<IDatabaseAuthEventLogger, DatabaseAuthEventLogger>();
        services.AddHostedService<AuthLogRetentionService>();

        // Register the PostgreSQL-based session validation service
        services.AddScoped<ISessionValidationService, PostgresSessionValidationService>();

        // Register passkey and registration services
        services.AddScoped<IPasskeyService, PasskeyService>();
        services.AddSingleton<IPasskeyEmailSender, SmtpPasskeyEmailSender>();
        services.AddScoped<IRegistrationService, RegistrationService>();

        // Register the custom authentication scheme
        services.AddAuthentication(SsoAuthOptions.DefaultScheme)
            .AddScheme<SsoAuthOptions, SsoAuthenticationHandler>(
                SsoAuthOptions.DefaultScheme,
                options => { });

        services.AddAuthorization();

        return services;
    }

    /// <summary>
    /// Initializes the PostgreSQL database: creates the database if it doesn't exist
    /// and enables the uuid-ossp extension. Call this during application startup.
    /// </summary>
    /// <param name="app">The <see cref="IApplicationBuilder"/> instance.</param>
    /// <returns>A task that represents the asynchronous initialization operation.</returns>
    public static async Task InitializeDatabaseAsync(this IApplicationBuilder app)
    {
        // Step 1: Create the database and enable uuid-ossp extension
        await DatabaseInitializer.InitializeAsync();

        // Step 2: Apply pending EF Core migrations
        using var scope = app.ApplicationServices.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        await dbContext.Database.MigrateAsync();
    }
}