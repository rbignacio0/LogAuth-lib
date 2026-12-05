# Tech Context: LogAuth.Client

## Languages & Frameworks

- .NET 9 / C# 13
- ASP.NET Core (Minimal APIs)
- Vanilla HTML5, CSS3, JavaScript (ES6+)
- SQL (PostgreSQL)

## NuGet Package

- Package ID: `LogAuth.Client`
- Project: `src/LogAuth.Client/LogAuth.Client.csproj`
- Target framework: `net9.0`
- Current project version: `1.0.0`
- The package exposes `AddCompanySsoAuthentication` and PostgreSQL-backed SSO session validation.
- The sample API, login template, Supabase OAuth endpoints, and Docker deployment are not part of the library package.

## Key NuGet Packages

- Microsoft.AspNetCore.Authentication (authentication handler base)
- Microsoft.Extensions.Http (IHttpClientFactory)
- Microsoft.EntityFrameworkCore and Microsoft.EntityFrameworkCore.Relational 9.0.2
- Npgsql.EntityFrameworkCore.PostgreSQL 9.0.2
- Swashbuckle.AspNetCore (Swagger/OpenAPI for sample app)
- xUnit, Moq (testing)

## Project Structure

```text
LogAuth-lib/
├── docs/                 # Technical context and implementation notes
├── requirements/         # Requirements docs + architecture image
├── src/
│   ├── LogAuth.Client/   # Reusable .NET 9 class library
│   ├── LogAuth.Client.Sample/  # Sample consumer app with Swagger
│   └── LogAuth.Client.Tests/   # xUnit test project
├── artifacts/            # Locally packed NuGet packages
├── login-template/       # HTML/JS login page template
├── postman/              # Postman collection + environment
├── Dockerfile            # Multi-stage Docker build for sample API
├── .gitignore            # Excludes local secret configuration
├── .dockerignore
├── deploy.ps1            # Local Docker deployment and readiness check
├── .clinerules
└── global_rules.md
```

## Configuration Patterns

- Secrets via environment variables (never hardcoded)
- `SsoAuthOptions` class for library configuration
- `appsettings.json` for sample app configuration
- `AuthServer__BaseUrl` for existing session validation
- `Supabase__Url`, `Supabase__AnonKey`, and `Supabase__CallbackUrl` for Supabase OAuth; the callback is an app URL
- PostgreSQL variables: `DB_HOST`, `DB_PORT`, `DB_NAME`, `DB_USER`, `DB_PASSWORD`
- SMTP passkey email variables: `Email__SmtpHost`, `Email__SmtpPort`, `Email__EnableSsl`, `Email__Username`, `Email__Password`, `Email__FromAddress`, `Email__FromName`
- Local Docker secrets: `deploy.ps1` optionally reads `SMTP_*`, `SMTPBOX_*`, `SMTP_ENCRYPTION`, `SUPABASE_ANON_KEY`, `SUPABASE_CALLBACK_URL`, and `SUPABASE_PROVIDER_CALLBACK_URL` values from root `.env.local`; this local secret file is excluded by `.gitignore` and `.dockerignore`. Deployment requires a non-empty Supabase anon/publishable key. The provider callback is for Supabase/Google/Facebook configuration; the app callback is passed to LogAuth as `Supabase__CallbackUrl`.
- AOL SMTP uses port 587 with STARTTLS (`SMTP_ENCRYPTION=tls`); port 465 implicit TLS is not supported.
- Verification-link base URL: `Email__VerificationBaseUrl`; local Docker deployment sets this to the LogAuth `/verify-email` page
- Database logging variables: `DatabaseLogging__AuditEnabled`, `DatabaseLogging__ErrorEnabled`, and `DatabaseLogging__RetentionDays` (minimum 30 days)
- Postman environment variables for test configuration
- Docker deployment publishes the API on `127.0.0.1:8085` without changing the existing nginx container. Readiness checks include the Swagger document and the four login branding assets.

## Login and OAuth Flow

- ASP.NET Core serves `login-template` from `wwwroot` with default-file and static-file middleware. The login branding consists of `assets/company-logo.png`, `assets/favicon.ico`, `assets/favicon.png`, and `assets/apple-touch-icon.png`, derived from `docs/specs/img.company-logo.jfif` by `login-template/convert_logo.py`.
- Successful passkey and Supabase OAuth sign-in navigate to `/welcome.html`; replace `login-template/welcome.html` with the consuming app's landing page.
- Login UI disables passkey request until email is valid, passkey login until email and six-digit code are valid, and account creation until names and email are valid.
- Email/passkey API calls use relative `/api/v1/...` URLs and therefore go to the same origin that serves the login page.
- `POST /api/v1/register` persists an unverified account and one-time email token before attempting SMTP delivery. On delivery failure it deletes the user and cascaded session, OAuth-account, and passkey records, including for a pre-existing account retried via registration. It returns 400 with `success: false`, `emailVerificationSent: false`, and `accountDeleted: true` when cleanup succeeds.
- If cleanup fails, `accountDeleted` is false and the response directs the user to support.
- The login page is single-screen and non-scrollable (`html`/`body` overflow hidden, card `max-height: 90vh`).
- `Email__VerificationBaseUrl` configures the LogAuth `/verify-email` landing page included in verification messages, together with URL-encoded `email` and `token` parameters. The recipient domain is never used to build this URL.
- `GET /verify-email` renders a confirmation UI only; opening the link does not mutate account state. The user action sends `POST /api/v1/verify-email` with JSON `{ "email": "...", "token": "..." }`. The service validates and consumes the token and sets `users.email_verified = true`.
- `POST /api/v1/request-passkey` requests a passkey for an existing, verified account.
- `POST /api/v1/login-with-passkey` validates a passkey and creates a session (requires verified email).
- Registration unit tests cover successful delivery and deletion of newly-created and pre-existing accounts, including related records, after delivery failure; run them with `.\\test.ps1 -RegistrationOnly`.
- Passkey requests generate a cryptographically random single-use code with a 10-minute expiry, email it via SMTP, and never return or log the code. SMTP credentials are supplied through environment-backed configuration.
- A passkey email configuration or delivery failure invalidates the generated code and maps to HTTP 503; configure SMTP before requesting passkeys.
- The template redirects to same-origin `/auth/google` or `/auth/facebook`.
- The sample creates a PKCE verifier/challenge, keeps the protected verifier in a short-lived HttpOnly cookie, and handles Supabase's app callback at `/auth/callback`.
- The server exchanges the authorization code at Supabase's PKCE token endpoint, validates the user through Supabase Auth, requires a confirmed email, then links the Supabase provider identity and issues a local LogAuth database session.
- Configure Google/Facebook provider credentials in Supabase. Provider consoles register `https://<project-ref>.supabase.co/auth/v1/callback`; Supabase's redirect allow-list separately includes the LogAuth `/auth/callback`.

## Database Schema (PostgreSQL)

- `users` table: id (UUID PK), email (unique), full_name, avatar_url, email_verified, role, created_at, `email_verification_token` (varchar 255, nullable), `email_verification_token_expires_at` (timestamptz, nullable)
- Database audit/error tables are `auth_audit_logs` and `auth_error_logs`; stored log fields are sanitized and retention cleanup runs at startup and every 24 hours.
- `oauth_accounts` table: id, user_id, provider, provider_account_id, created_at
- `sessions` table: token (PK), user_id, expires_at
- `passkeys` table: id (UUID PK), user_id, code (6-digit), expires_at, used, created_at
