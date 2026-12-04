# Postman Collection: LogAuth.Client SSO Authentication

## Overview
This Postman collection tests the SSO authentication provided by the `LogAuth.Client` .NET library.

## Prerequisites

1. **Run the sample API**
   ```bash
   cd src/LogAuth.Client.Sample
   dotnet run
   ```
   The API will be available at the URL printed by ASP.NET Core, with Swagger UI at `/swagger`. For the local Docker deployment, use `http://logauth-lib.localhost:8085`.

2. **Obtain a session cookie**
   Open the sample API origin in a browser and click **Continue with Google** or **Continue with Facebook**.
   The interactive OAuth flow uses the sample's `/auth/{provider}` and `/auth/callback` endpoints; on success,
   the browser receives the HttpOnly `LogAuth.Client` cookie automatically. Configure Supabase Auth and its
   redirect allow-list as described in the root README before testing social sign-in.

3. **Set the Postman environment variable**
   - Import `LogAuth.Client.postman_environment.json` into Postman
   - Set `baseUrl` to the sample API origin (`http://logauth-lib.localhost:8085` for local Docker)
   - Set `sessionToken` to the `LogAuth.Client` cookie value if you need to call cookie-authenticated requests from Postman
   - Optionally set `expectedRole` (default: `"user"`)

## Collection Requests

| Request | Description | Expected Status |
|---------|-------------|-----------------|
| `POST /api/v1/register` | Creates or reuses an unverified account. `success` confirms persistence; `emailVerificationSent` and `accountDeleted` report delivery and cleanup status separately. | 200 OK on success; 400 on delivery failure |
| `GET /verify-email` | Displays the confirmation page from an email link; opening it does not update the database. | 200 OK |
| `POST /api/v1/verify-email` | Validates the email and one-time token, sets `email_verified = true`, and consumes the token. | 200 OK |
| `GET /api/v1/test-auth` | Validates SSO session cookie and returns user profile | 200 OK |
| `GET /api/v1/test-auth/unauthorized` | Negative test — confirms 401 without valid session | 401 Unauthorized |

### Test email verification

1. Set `baseUrl` to the sample API origin. The imported environment defaults to the local Docker URL.
2. Set `verificationEmail` to an address you control and run **POST /api/v1/register**. A successful response has `success: true` and `emailVerificationSent: true`. On delivery failure the API returns 400, sets `success: false` and `accountDeleted: true`, and deletes the user plus related sessions, OAuth links, and passkeys. This deletion also applies if registration was retried for an existing account. If `accountDeleted` is false, cleanup failed; contact support. The generated token is never returned by the API.
3. Copy the token from the email into the secret `verificationToken` variable.
4. Run **GET /verify-email - Open Confirmation Page** to confirm the link page loads. GET does not change `email_verified`.
5. Click **Verify email** on that page, or run **POST /api/v1/verify-email - Confirm Email** in Postman. The POST verifies the token and updates the database.
6. Clear `verificationToken` from the environment after testing. Tokens are sensitive and expire after 24 hours.

The verification URL is controlled by `Email__VerificationBaseUrl`; it must point to the LogAuth application, not the recipient's email-provider domain.

## Test Scripts
The collection includes automated Postman test scripts that verify:
- HTTP status codes (200, 401)
- Registration success includes `emailVerificationSent: true` and no passkey
- Registration email failure returns 400 and `accountDeleted: true` after removing the user and related records
- Verification confirmation page loads on GET without verifying automatically
- Verification POST success
- JSON content type
- Presence of `authenticated`, `username`, `email`, `role`, and `timestamp` fields
- Email format validation (email-as-username pattern)
- Role claim presence (RBAC)
- Email stored in `expectedEmail` environment variable for reuse

## Swagger UI
The same `/api/v1/test-auth` endpoint is documented in Swagger UI at `{{baseUrl}}/swagger` for interactive browser-based testing.

## Import Instructions
1. Open Postman
2. Click **Import**
3. Select both `LogAuth.Client.postman_collection.json` and `LogAuth.Client.postman_environment.json`
4. Select the environment from the dropdown in the top-right
5. Run the collection