# LogAuth

LogAuth is a .NET 9 authentication client library and sample ASP.NET Core API. It demonstrates validating SSO sessions from PostgreSQL, role-based authorization, email passkey login, and Google/Facebook sign-in through Supabase Auth.

## Features

- ASP.NET Core authentication integration with role claims
- PostgreSQL-backed users, sessions, OAuth accounts, and one-time passkeys
- Six-digit passkeys with a 10-minute expiration and SMTP email delivery on passkey requests
- Login template with JFIF-derived PNG/ICO branding, same-origin passkey and Supabase OAuth flows, plus a replaceable post-login welcome page
- Swagger UI and a Postman collection for API validation
- Local Docker deployment script

## Repository layout

| Path                                                       | Description                                 |
| ---------------------------------------------------------- | ------------------------------------------- |
| [`src/LogAuth.Client/`](src/LogAuth.Client/)               | Reusable .NET authentication library        |
| [`src/LogAuth.Client.Sample/`](src/LogAuth.Client.Sample/) | ASP.NET Core sample API and login page host |
| [`src/LogAuth.Client.Tests/`](src/LogAuth.Client.Tests/)   | xUnit tests                                 |
| [`login-template/`](login-template/)                       | Static login page assets                    |
| [`postman/`](postman/)                                     | Postman collection and environment          |

| [`postman/`](postman/) | Postman collection and environment |
| [`Dockerfile`](Dockerfile) | Multi-stage Docker build |
| [`deploy.ps1`](deploy.ps1) | Local Docker build and deployment |

## Requirements

- .NET 9 SDK
- PostgreSQL
- Docker Desktop (for container deployment)

The sample expects PostgreSQL to be reachable at `localhost:5433` when running outside Docker. It creates/applies its EF Core migrations at startup.

## Run locally

1. Configure the database environment variables in PowerShell:

   ```powershell
   $env:DB_HOST = "localhost"
   $env:DB_PORT = "5433"
   $env:DB_NAME = "uuid-ossp"
   $env:DB_USER = "postgres"
   $env:DB_PASSWORD = "<your-database-password>"
   ```

2. Configure SMTP for passkey email (see [Configuration](#configuration)).

3. Start the sample API:

   ```powershell
   dotnet run --project src/LogAuth.Client.Sample/LogAuth.Client.Sample.csproj
   ```

The local URL is printed by ASP.NET Core at startup. Swagger is available at `/swagger` when the app is running in the Development environment.

The sign-in page is at `/`. After successful passkey or Google/Facebook sign-in, users are sent to `/welcome.html`. Replace `login-template/welcome.html` with your application's landing page; the sample project and Docker publish include files from `login-template/` in `wwwroot`. The header uses `login-template/assets/company-logo.png`, and the page includes transparent ICO, PNG, and Apple touch favicon assets generated from `docs/specs/img.company-logo.jfif`.

Regenerate branding assets with:

```powershell
python .\login-template\convert_logo.py
```

The **Request Passkey** button is enabled only for a valid email address. **Sign in with Passkey** requires a valid email and six-digit passkey, and **Create Account** requires first name, last name, and a valid email. The Google and Facebook buttons remain available independently. These enabled/disabled states are covered by the login UI tests:

```powershell
node --test .\login-template\tests\auth-ui.test.js
```

## Run tests

```powershell
.\test.ps1
```

Run both the UI tests and .NET unit tests:

```powershell
node --test .\login-template\tests\auth-ui.test.js
.\test.ps1
```

Run just the registration regression tests:

```powershell
.\test.ps1 -RegistrationOnly
```

These tests verify successful verification-email delivery and deletion of newly created and pre-existing user records (including related sessions, OAuth links, and passkeys) when delivery fails. The script runs `dotnet test` for `src/LogAuth.Client.Tests/LogAuth.Client.Tests.csproj`.

## Configuration

The sample uses environment variables for database credentials and SMTP settings. Never commit real credentials.

### PostgreSQL

| Variable      | Description       |
| ------------- | ----------------- |
| `DB_HOST`     | PostgreSQL host   |
| `DB_PORT`     | PostgreSQL port   |
| `DB_NAME`     | Database name     |
| `DB_USER`     | Database user     |
| `DB_PASSWORD` | Database password |

### Passkey email (SMTP)

| Variable                     | Default                              | Description                                                                                                                          |
| ---------------------------- | ------------------------------------ | ------------------------------------------------------------------------------------------------------------------------------------ |
| `Email__SmtpHost`            | —                                    | SMTP hostname; required for passkey email                                                                                            |
| `Email__SmtpPort`            | `587`                                | SMTP port                                                                                                                            |
| `Email__EnableSsl`           | `true`                               | Enable TLS for SMTP                                                                                                                  |
| `Email__Username`            | —                                    | SMTP authentication username                                                                                                         |
| `Email__Password`            | —                                    | SMTP authentication password                                                                                                         |
| `Email__FromAddress`         | —                                    | Valid sender address; required for passkey email                                                                                     |
| `Email__FromName`            | `LogAuth`                            | Sender display name                                                                                                                  |
| `Email__SmtpBoxApiKey`       | —                                    | SMTPBox API key for authentication and delivery tracking                                                                             |
| `Email__SmtpBoxInboxId`      | —                                    | SMTPBox inbox ID to associate emails with a specific inbox                                                                           |
| `Email__VerificationBaseUrl` | `http://localhost:8085/verify-email` | Absolute LogAuth verification-link endpoint; local Docker deployment sets this to `http://logauth-lib.localhost:<port>/verify-email` |

### Supabase Google and Facebook sign-in

The sample starts OAuth at `/auth/google` or `/auth/facebook`, keeps the PKCE verifier in a short-lived protected, HttpOnly cookie, and handles the Supabase callback at `/auth/callback`. The authorization-code exchange and Supabase user lookup happen on the server. Only a Supabase user with a confirmed email is linked to a local user and issued a `LogAuth.Client` session. The browser never receives Supabase access tokens.

| Variable                | Description                                                                                                                                              |
| ----------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `Supabase__Url`         | Supabase project URL or REST API URL ending in `/rest/v1/`; the sample normalizes either form to the project root for Auth API calls                     |
| `Supabase__AnonKey`     | Supabase anon/publishable key; supply it through the environment and do not commit it                                                                    |
| `Supabase__CallbackUrl` | Absolute app callback URL registered in Supabase's redirect URL allow-list; `deploy.ps1` defaults to `http://logauth-lib.localhost:<port>/auth/callback` |

Enable Google and Facebook under Supabase Auth providers. In each provider's console, register Supabase's provider callback URL (`https://<project-ref>.supabase.co/auth/v1/callback`). In Supabase Auth URL configuration, allow-list the LogAuth app callback URL above. `redirectTo` in the Supabase flow is the app callback, not the provider callback URL.

For Facebook, open the exact Meta app whose App ID is configured in Supabase (the observed OAuth request uses App ID `1470254425311791`), then open **App Settings → Basic**. Add both hosts used in the Facebook OAuth request to **App Domains** (domain only, without scheme, port, or path):

```text
cmzaefkowoheteqnnbpe.supabase.co
logauth-lib.localhost
```

The first host is Facebook's `redirect_uri` (the Supabase callback); the second is Supabase's `redirect_to` (the local LogAuth callback). The Meta app must be the same app whose App ID and secret are configured under Supabase's Facebook provider.

Then open **Facebook Login → Settings** and add this exact URL to **Valid OAuth Redirect URIs**:

```text
https://cmzaefkowoheteqnnbpe.supabase.co/auth/v1/callback
```

Ensure **Client OAuth Login** and **Web OAuth Login** are enabled. In Supabase **Authentication → Providers → Facebook**, configure the Meta App ID and App Secret for the same Facebook app. Do not add `localhost:3000` or the LogAuth `/auth/callback` URL as Facebook's provider redirect URI; Supabase is the OAuth broker, so Meta redirects back to Supabase first.

For the default local Docker deployment, set Supabase **Authentication → URL Configuration** as follows:

- **Site URL:** `http://logauth-lib.localhost:8085`
- **Additional Redirect URLs:** `http://logauth-lib.localhost:8085/auth/callback`

The additional redirect URL must exactly match `Supabase__CallbackUrl` (including scheme, host, port, and path). If Supabase does not allow the requested callback URL, it falls back to the Site URL; a Site URL such as `http://localhost:3000` sends the browser to the wrong local service after Google sign-in. The Google Cloud OAuth client's authorized redirect URI must separately be Supabase's provider callback (`https://<project-ref>.supabase.co/auth/v1/callback`), not the LogAuth app callback.

Open the login page using **`http://logauth-lib.localhost:8085/`** for the entire OAuth flow. Do not start sign-in from `http://localhost:8085` or `http://127.0.0.1:8085`; the PKCE verifier is kept in a short-lived cookie scoped to the callback host. If Google sends you to `http://localhost:3000/?code=...`, Supabase is falling back to its Site URL: recheck the Site URL and Additional Redirect URLs above, save them, and start a fresh sign-in.

For local Docker deployment, set the Supabase key before running `.\deploy.ps1`:

```powershell
$env:SUPABASE_ANON_KEY = "<your-supabase-anon-key>"
.\deploy.ps1
```

The key can also be stored in the ignored repository-root `.env.local` file:

```text
SUPABASE_ANON_KEY=<your-supabase-anon-key>
SUPABASE_PROVIDER_CALLBACK_URL=https://cmzaefkowoheteqnnbpe.supabase.co/auth/v1/callback
SUPABASE_CALLBACK_URL=http://logauth-lib.localhost:8085/auth/callback
```

`SUPABASE_PROVIDER_CALLBACK_URL` is configured in Google/Facebook provider consoles. `SUPABASE_CALLBACK_URL` is the LogAuth app callback allow-listed in Supabase URL Configuration.

For a direct local run, set `Supabase__AnonKey` and `Supabase__CallbackUrl` in the process environment. OAuth endpoints return a configuration error if either required value is missing/invalid.

### Database audit and error logs

The sample enables database audit and error logs by default. They are stored separately in `auth_audit_logs` and `auth_error_logs`. Audit entries cover registration, passkey request/sign-in outcomes, and email verification/resend outcomes. There are no administrative endpoints in this sample, so it does not produce admin-action entries.

| Variable                         | Default | Description                                             |
| -------------------------------- | ------- | ------------------------------------------------------- |
| `DatabaseLogging__AuditEnabled`  | `true`  | Enable or disable audit event persistence               |
| `DatabaseLogging__ErrorEnabled`  | `true`  | Enable or disable sanitized error persistence           |
| `DatabaseLogging__RetentionDays` | `30`    | Delete records older than this many days; minimum is 30 |

Audit records store event type, outcome, optional user ID, and UTC timestamp. Error records store operation, exception type, optional user ID, and UTC timestamp. Emails, passkeys, verification tokens, exception messages, and stack traces are not stored in these tables. Cleanup runs at startup and every 24 hours. Override the environment variables to switch either log type off independently; the retention setting applies to both tables.

`POST /api/v1/request-passkey` generates and emails a one-time passkey to a registered address. The subject is `Log Authorization - Authorization Request` and does not contain the passkey. The email displays the six digits separated by spaces, with the greeting and instructions separated by blank lines, and states that the passkey expires in 10 minutes. The login page removes whitespace from a pasted passkey automatically, so copying the spaced code from the email works directly. The endpoint does not include the code in its response; if delivery fails, the code is invalidated and the API returns an error (HTTP 503 for delivery/configuration failures). For account privacy, the success message is generic for registered and unregistered addresses. SMTP settings must be configured for delivery.

`POST /api/v1/register` creates or reuses an unverified user and stores a one-time verification token before attempting email delivery. HTTP 200 with `success: true` means the account and token were saved and `emailVerificationSent: true` confirms delivery. If delivery fails, LogAuth deletes the user record and its related sessions, OAuth links, and passkeys; the API returns HTTP 400 with `success: false`, `emailVerificationSent: false`, and `accountDeleted: true`. This deletion also applies when registration was retried for an existing account. If cleanup itself fails, `accountDeleted` is false and the response directs the user to contact support. The verification email subject is `LogAuth - Verify Your Email Address` and contains a link to the configured LogAuth `Email__VerificationBaseUrl`, with the recipient email and token included as URL-encoded query parameters. The token expires after 24 hours. No passkey is issued until the email is verified.

Opening the emailed `GET /verify-email?email=...&token=...` link only displays a confirmation page; it does not change the database. Clicking **Verify email** on that page posts the email and token to `POST /api/v1/verify-email`; the server validates the token and updates `email_verified` to `true`. After successful verification, the user can log in with passkey, Google, or Facebook. The Postman collection includes registration, confirmation-page, and verification POST requests; obtain the token from the email and set the `verificationToken` environment variable before testing the POST directly.

The separate registration endpoint previously returned its generated passkey in its response; it now sends a verification email instead and does not return a passkey.

To request a passkey, use the login page or send a `POST` request with a JSON body containing the email address. For example:

```powershell
Invoke-RestMethod `
  -Method Post `
  -Uri "http://logauth-lib.localhost:8085/api/v1/request-passkey" `
  -ContentType "application/json" `
  -Body '{"email":"user@example.com"}'
```

The passkey is delivered by email and is intentionally not returned by the endpoint. Opening the endpoint with `GET` displays usage information only.

### Authentication server

| Setting               | Description                                                              |
| --------------------- | ------------------------------------------------------------------------ |
| `AuthServer__BaseUrl` | Existing auth-server base URL used by the sample's SSO validation client |

Google and Facebook OAuth settings are documented in [Supabase Google and Facebook sign-in](#supabase-google-and-facebook-sign-in) above. Provider client credentials are configured in Supabase; the LogAuth application only needs its Supabase project URL, anon/publishable key, and app callback URL.

#### Email verification

Accounts created through `POST /api/v1/register` start with `email_verified = false`. The emailed one-time token must be confirmed via `POST /api/v1/verify-email` before the account can request or use a passkey. Google/Facebook sign-in instead requires a confirmed Supabase email; the OAuth callback maps that verified identity to a local account and marks it verified. Protected endpoints require the `email_verified` claim via the `RequireVerifiedEmail` authorization policy.

The verification token expires after 24 hours.

## API endpoints

| Method | Path                             | Description                                                                                 |
| ------ | -------------------------------- | ------------------------------------------------------------------------------------------- |
| `POST` | `/api/v1/register`               | Register a user and send an email verification token (no passkey issued until verified)     |
| `GET`  | `/verify-email`                  | Display a confirmation page from an email link; does not update the database                |
| `POST` | `/api/v1/verify-email`           | Verify a user's email address using a one-time verification token; updates `email_verified` |
| `POST` | `/api/v1/request-passkey`        | Request an emailed passkey for an existing, verified account                                |
| `POST` | `/api/v1/login-with-passkey`     | Authenticate with an email and passkey (requires verified email)                            |
| `GET`  | `/api/v1/test-auth`              | Validate the session cookie (protected, requires verified email)                            |
| `GET`  | `/api/v1/test-auth/unauthorized` | Test the unauthorized response                                                              |

The request-passkey endpoint accepts a JSON body such as:

```json
{
  "email": "user@example.com"
}
```

## Deploy with Docker

Set the database password and SMTP environment variables in the current PowerShell session, or put SMTP settings in `.env.local` at the repository root. `.env.local` is excluded from Git and Docker build context, and `deploy.ps1` loads it without echoing its values. `deploy.ps1` maps the `SMTP_*` and `SMTPBOX_*` names to the application's `Email__*` settings. `SMTP_ENCRYPTION` accepts `tls`, `ssl`, `none`, or `off`. The SMTP From address must be allowed by your SMTP provider.

Example `.env.local` settings (replace placeholders locally; do not commit the file):

```dotenv
SMTP_HOST=smtp.aol.com
SMTP_PORT=587
SMTP_USERNAME=your-aol-address@aol.com
SMTP_PASSWORD=your-aol-app-password
SMTP_ENCRYPTION=tls
SMTP_FROM_ADDRESS=your-aol-address@aol.com
SMTP_FROM_NAME=LogAuth
```

```powershell
$env:DB_PASSWORD = "<your-database-password>"
$env:SMTP_HOST = "<your-smtp-host>"
$env:SMTP_PORT = "587"
$env:SMTP_USERNAME = "<your-smtp-username>"
$env:SMTP_PASSWORD = "<your-smtp-password>"
$env:SMTP_ENCRYPTION = "tls"
$env:SMTP_FROM_ADDRESS = "<your-verified-sender-address>"
$env:SMTP_FROM_NAME = "LogAuth"
$env:SMTPBOX_API_KEY = "<your-smtpbox-api-key>"
$env:SMTPBOX_INBOX_ID = "<your-smtpbox-inbox-id>"
.\deploy.ps1
```

The image build runs the .NET unit tests before publishing the sample API. The script replaces the `logauth-lib` container with rollback protection and publishes the app on `127.0.0.1:8085` only if the image builds successfully. It does not modify the existing nginx container.

- Login page: <http://logauth-lib.localhost:8085/>
- Post-login welcome page: <http://logauth-lib.localhost:8085/welcome.html>
- Swagger UI: <http://logauth-lib.localhost:8085/swagger>
- API base URL: <http://logauth-lib.localhost:8085/api/v1>

Set the SMTP variables before deployment or save them in `.env.local` to pass them to the container. `DB_PASSWORD` is required; when it is not set, the script prompts securely for it. To change the SMTP provider or rotate SMTP credentials for an existing deployment, update the `SMTP_*` variables in `.env.local` and run `deploy.ps1` again; Docker container environment settings take effect when the replacement container is created.

For AOL SMTP, use port `587` with STARTTLS (`SMTP_ENCRYPTION=tls`). Set `SMTP_USERNAME` and `SMTP_FROM_ADDRESS` to the AOL account address and use an AOL app password for `SMTP_PASSWORD`. Save these settings in the ignored `.env.local` file or load the password securely into the PowerShell process environment; never put credentials in tracked documentation or source:

```powershell
$env:SMTP_HOST = "smtp.aol.com"
$env:SMTP_PORT = "587"
$env:SMTP_USERNAME = "your-aol-address@aol.com"
$env:SMTP_FROM_ADDRESS = $env:SMTP_USERNAME
$env:SMTP_FROM_NAME = "LogAuth"
$env:SMTP_ENCRYPTION = "tls"

$smtpPassword = Read-Host "AOL app password" -AsSecureString
try {
    $env:SMTP_PASSWORD = [System.Net.NetworkCredential]::new("", $smtpPassword).Password
    .\deploy.ps1
}
finally {
    Remove-Item Env:\SMTP_PASSWORD -ErrorAction SilentlyContinue
    $smtpPassword.Dispose()
}
```

Port `465` uses implicit TLS and is not supported by the current `System.Net.Mail.SmtpClient` configuration; use port `587` with STARTTLS instead. The deployment script reads `.env.local` from the repository root, and the file is excluded from Git and Docker build context. SMTP settings are passed into the Docker container environment, so restrict access to the Docker host and container metadata. If SMTP host/sender settings are absent or mail delivery fails, a passkey request returns HTTP 503; set the mail configuration and redeploy.

## Distribution

### NuGet Project

The reusable ASP.NET Core authentication library is the `LogAuth.Client` project at `src/LogAuth.Client/LogAuth.Client.csproj`. It targets `net9.0`; its package ID is `LogAuth.Client`, and the project currently sets the package version to `1.0.0`.

The package provides the `AddCompanySsoAuthentication` service-registration extension, PostgreSQL-backed session validation, and the authentication handler that creates the user's claims. The login template, sample API endpoints, Supabase OAuth routes, and Docker deployment belong to the repository's sample application and are not included as a hosted application in the NuGet package.

To build the NuGet package locally:

```powershell
dotnet pack src/LogAuth.Client/LogAuth.Client.csproj --configuration Release --output artifacts
```

The resulting `.nupkg` is written to `artifacts/`. To consume a published release from a configured NuGet feed:

```powershell
dotnet add package LogAuth.Client --version 1.0.0
```

For local development, add the generated package from the repository's `artifacts` folder:

```powershell
dotnet add package LogAuth.Client --version 1.0.0 --source artifacts
```

### Use the library

The consuming application must target .NET 9, provide the PostgreSQL connection settings, and configure the required authentication-server base URL. The library reads `DB_HOST`, `DB_PORT`, `DB_NAME`, `DB_USER`, and `DB_PASSWORD` from the process environment; `DB_PASSWORD` is required.

```csharp
using LogAuth.Client;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddCompanySsoAuthentication(options =>
{
    options.AuthServerBaseUrl =
        builder.Configuration["AuthServer:BaseUrl"]
        ?? throw new InvalidOperationException("AuthServer:BaseUrl must be configured.");
    options.CookieName = "LogAuth.Client";
});

var app = builder.Build();

await app.InitializeDatabaseAsync();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/private", (HttpContext context) => new
{
    email = context.User.Identity?.Name,
    role = context.User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value
}).RequireAuthorization();

app.Run();
```

Configure `AuthServer:BaseUrl` (or the environment variable `AuthServer__BaseUrl`) to the central authentication server URL. `InitializeDatabaseAsync` initializes the PostgreSQL database and applies pending migrations. See [Configuration](#configuration) and [Run locally](#run-locally) for the sample application's complete setup.

## Related documentation

- [Postman collection guide](postman/README.md)
