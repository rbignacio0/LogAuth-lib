using LogAuth.Client;
using LogAuth.Client.Data;
using LogAuth.Client.DTOs;
using LogAuth.Client.Sample;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi.Models;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);
builder.Services.Configure<PasskeyEmailOptions>(builder.Configuration.GetSection("Email"));
builder.Services.Configure<SupabaseOAuthOptions>(builder.Configuration.GetSection("Supabase"));
builder.Services.AddHttpClient<SupabaseOAuthService>();
builder.Services.AddDataProtection();

// Add services to the container.
builder.Services.AddCompanySsoAuthentication(options =>
{
    options.AuthServerBaseUrl = builder.Configuration["AuthServer:BaseUrl"] ?? "http://localhost:3000";
    options.CookieName = "LogAuth.Client";
    options.EnableSlidingExpiration = true;
    options.SlidingExpirationThresholdMinutes = 720;
});

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

// Authorization policy: require a verified email to access protected endpoints.
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("RequireVerifiedEmail", policy =>
        policy.RequireClaim("email_verified", "true"));
});
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "LogAuth.Client Sample API",
        Version = "v1",
        Description = "Sample ASP.NET Core Web API demonstrating the LogAuth.Client SSO authentication library with PostgreSQL integration. " +
                      "Use /api/v1/test-auth to validate your SSO session cookie against the local PostgreSQL database (uuid-ossp).",
        Contact = new Microsoft.OpenApi.Models.OpenApiContact
        {
            Name = "Log Auth Team",
            Email = "rbignacio@gmail.com"
        }
    });

    // Document the cookie-based authentication scheme
    c.AddSecurityDefinition("LogAuth.Client Cookie", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.ApiKey,
        In = ParameterLocation.Cookie,
        Name = "LogAuth.Client",
        Description = "SSO session cookie validated against PostgreSQL database."
    });

    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "LogAuth.Client Cookie"
                }
            },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

app.MapGet("/auth/{provider}", (
    string provider,
    IOptions<SupabaseOAuthOptions> options,
    IDataProtectionProvider dataProtectionProvider,
    HttpContext context) =>
{
    if (!SupabaseOAuthFlow.IsSupportedProvider(provider))
    {
        return Results.NotFound();
    }

    try
    {
        if (string.IsNullOrWhiteSpace(options.Value.AnonKey))
        {
            throw new InvalidOperationException("Supabase:AnonKey is not configured.");
        }

        var verifier = SupabaseOAuthFlow.CreateCodeVerifier();
        var challenge = SupabaseOAuthFlow.CreateCodeChallenge(verifier);
        var authorizationUri = SupabaseOAuthFlow.BuildAuthorizationUri(
            options.Value,
            provider,
            challenge);
        var protectedFlow = dataProtectionProvider
            .CreateProtector("LogAuth.SupabaseOAuth.Pkce.v1")
            .Protect(JsonSerializer.Serialize(new OAuthFlowCookie(provider.ToLowerInvariant(), verifier)));
        context.Response.Cookies.Append(
            "LogAuth.Supabase.Pkce",
            protectedFlow,
            new CookieOptions
            {
                HttpOnly = true,
                Secure = context.Request.IsHttps,
                SameSite = SameSiteMode.Lax,
                IsEssential = true,
                MaxAge = TimeSpan.FromMinutes(10),
                Path = "/auth/callback"
            });

        return Results.Redirect(authorizationUri.AbsoluteUri);
    }
    catch (InvalidOperationException exception)
    {
        return Results.Problem(
            title: "Social sign-in is not configured.",
            detail: exception.Message,
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
})
.WithName("BeginSupabaseOAuth");

app.MapGet("/auth/callback", async (
    HttpContext context,
    IDataProtectionProvider dataProtectionProvider,
    SupabaseOAuthService supabaseOAuthService,
    IDatabaseAuthEventLogger databaseAuthEventLogger,
    ILoggerFactory loggerFactory,
    CancellationToken cancellationToken) =>
{
    const string cookieName = "LogAuth.Supabase.Pkce";
    context.Response.Cookies.Delete(cookieName, new CookieOptions
    {
        HttpOnly = true,
        Secure = context.Request.IsHttps,
        SameSite = SameSiteMode.Lax,
        Path = "/auth/callback"
    });

    if (!context.Request.Cookies.TryGetValue(cookieName, out var protectedFlow) ||
        string.IsNullOrWhiteSpace(protectedFlow))
    {
        return Results.Redirect("/?oauthError=supabase_oauth_failed");
    }

    try
    {
        var flowJson = dataProtectionProvider
            .CreateProtector("LogAuth.SupabaseOAuth.Pkce.v1")
            .Unprotect(protectedFlow);
        var flow = JsonSerializer.Deserialize<OAuthFlowCookie>(flowJson);
        var code = context.Request.Query["code"].ToString();
        var providerError = context.Request.Query["error"].ToString();
        if (flow is null ||
            !SupabaseOAuthFlow.IsSupportedProvider(flow.Provider) ||
            string.IsNullOrWhiteSpace(flow.CodeVerifier) ||
            !string.IsNullOrEmpty(providerError) ||
            string.IsNullOrWhiteSpace(code))
        {
            return Results.Redirect("/?oauthError=supabase_oauth_failed");
        }

        var sessionToken = await supabaseOAuthService.ExchangeCodeAndCreateSessionAsync(
            flow.Provider,
            code,
            flow.CodeVerifier,
            cancellationToken);
        context.Response.Cookies.Append("LogAuth.Client", sessionToken, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Lax,
            Expires = DateTimeOffset.UtcNow.AddDays(7)
        });
        return Results.Redirect("/welcome.html");
    }
    catch (Exception exception)
    {
        loggerFactory.CreateLogger("SupabaseOAuth").LogError(
            exception,
            "Supabase OAuth callback failed.");
        try
        {
            await databaseAuthEventLogger.WriteErrorAsync(
                "supabase_oauth_callback",
                null,
                exception,
                cancellationToken);
        }
        catch (Exception persistenceException)
        {
            loggerFactory.CreateLogger("SupabaseOAuth").LogError(
                persistenceException,
                "Failed to persist Supabase OAuth callback error.");
        }

        return Results.Redirect("/?oauthError=supabase_oauth_failed");
    }
})
.WithName("CompleteSupabaseOAuth");

app.MapGet("/verify-email", () =>
{
    var page = """
        <!DOCTYPE html>
        <html lang="en">
        <head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>Verify email - LogAuth</title></head>
        <body style="font-family: Arial, sans-serif; max-width: 560px; margin: 15vh auto; padding: 24px; color: #1f2937;">
          <main>
            <h1>Verify your email</h1>
            <p id="verificationStatus" role="status" aria-live="polite">Confirm your email address to finish verifying your LogAuth account.</p>
            <button id="verifyEmailButton" type="button" style="padding: 10px 18px; border: 0; border-radius: 4px; background: #2563eb; color: white; font-size: 16px; cursor: pointer;">Verify email</button>
            <a href="/" style="color: #2563eb;">Return to LogAuth sign in</a>
          </main>
          <script>
            const button = document.getElementById('verifyEmailButton');
            const status = document.getElementById('verificationStatus');
            button.addEventListener('click', async () => {
              const params = new URLSearchParams(window.location.search);
              const email = params.get('email');
              const token = params.get('token');
              if (!email || !token) {
                status.textContent = 'This verification link is missing required information. Request a new verification email.';
                button.disabled = true;
                return;
              }

              button.disabled = true;
              button.textContent = 'Verifying...';
              try {
                const response = await fetch('/api/v1/verify-email', {
                  method: 'POST',
                  headers: { 'Content-Type': 'application/json' },
                  body: JSON.stringify({ email, token })
                });
                const result = await response.json();
                if (!response.ok || !result.success) {
                  throw new Error(result.error || 'The verification link is invalid or has expired.');
                }

                status.textContent = 'Your email address is verified. You can now sign in to LogAuth.';
                button.hidden = true;
              } catch (error) {
                status.textContent = error.message || 'Email verification failed. Please request a new verification email.';
                button.disabled = false;
                button.textContent = 'Try again';
              }
            });
          </script>
        </body>
        </html>
        """;
    return Results.Content(page, "text/html; charset=utf-8");
})
.WithName("VerifyEmailLink");

// Initialize the PostgreSQL database (creates database and enables uuid-ossp extension)
await app.InitializeDatabaseAsync();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "LogAuth.Client Sample API v1");
        c.RoutePrefix = "swagger";
    });
}

app.UseHttpsRedirection();

app.UseDefaultFiles();
app.UseStaticFiles();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

// Protected test endpoint for Postman and Swagger validation
// Returns the authenticated user's profile (email, role, etc.)
// Requires a verified email address.
app.MapGet("/api/v1/test-auth", [Authorize(Policy = "RequireVerifiedEmail")] (ClaimsPrincipal user) =>
{
    return Results.Ok(new
    {
        message = "SSO session validated successfully",
        authenticated = true,
        username = user.Identity?.Name,
        userId = user.FindFirstValue(ClaimTypes.NameIdentifier),
        email = user.FindFirstValue(ClaimTypes.Email),
        fullName = user.FindFirstValue("full_name"),
        avatarUrl = user.FindFirstValue("avatar_url"),
        emailVerified = user.FindFirstValue("email_verified") == "true",
        role = user.FindFirstValue(ClaimTypes.Role),
        authenticationType = user.Identity?.AuthenticationType,
        timestamp = DateTimeOffset.UtcNow
    });
})
.WithName("TestAuth");

// Unauthorized test endpoint (negative test for Postman)
app.MapGet("/api/v1/test-auth/unauthorized", (HttpContext context) =>
{
    return Results.Unauthorized();
})
.WithName("TestAuthUnauthorized");

// Register a new user (email + verification token generation, no passkey issued until verified)
app.MapPost("/api/v1/register", async (
    RegisterRequest request,
    IRegistrationService registrationService) =>
{
    var result = await registrationService.RegisterAsync(request);
    return result.Success ? Results.Ok(result) : Results.BadRequest(result);
})
.WithName("Register");

// Verify a user's email address using a one-time verification token.
// After verification, the user can log in with passkey, Google, or Facebook.
app.MapPost("/api/v1/verify-email", async (
    VerifyEmailRequest request,
    IRegistrationService registrationService) =>
{
    var result = await registrationService.VerifyEmailAsync(request);
    return result.Success ? Results.Ok(result) : Results.BadRequest(result);
})
.WithName("VerifyEmail");

app.MapGet("/api/v1/request-passkey", () =>
    Results.Ok(new
    {
        message = "Request a passkey with POST from the login page or an API client.",
        method = "POST",
        contentType = "application/json",
        requestBody = new { email = "user@example.com" }
    }))
.WithName("RequestPasskeyUsage");

// Request a new passkey for an existing user (login step 1)
app.MapPost("/api/v1/request-passkey", async (
    RequestPasskeyRequest request,
    IRegistrationService registrationService) =>
{
    var result = await registrationService.RequestPasskeyAsync(request);
    if (result.Success)
    {
        return Results.Ok(result);
    }

    return result.Error == "A valid email address is required."
        ? Results.BadRequest(result)
        : Results.Json(result, statusCode: StatusCodes.Status503ServiceUnavailable);
})
.WithName("RequestPasskey");

// Login with email and 6-digit passkey (login step 2)
app.MapPost("/api/v1/login-with-passkey", async (
    LoginWithPasskeyRequest request,
    IRegistrationService registrationService,
    HttpContext context) =>
{
    var result = await registrationService.LoginWithPasskeyAsync(request);
    if (!result.Success)
    {
        return Results.BadRequest(result);
    }

    // Set the session cookie
    context.Response.Cookies.Append("LogAuth.Client", result.SessionToken ?? string.Empty, new CookieOptions
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Lax,
        Expires = DateTimeOffset.UtcNow.AddDays(7)
    });

    return Results.Ok(result);
})
.WithName("LoginWithPasskey");

app.Run();

internal sealed record OAuthFlowCookie(string Provider, string CodeVerifier);