# Account creation and authentication

This vertical slice connects the React frontend to the Edge/BFF, the Account
Service, Keycloak, and the `account_db` PostgreSQL database.

## User flow

1. `/register` sends the registration form to `POST /bff/v1/auth/register`.
2. The Account Service validates the request, creates an unverified-email user
   in Keycloak, and atomically stores the profile plus a hashed verification
   code in PostgreSQL. If PostgreSQL fails, it makes a best-effort compensating
   delete in Keycloak.
3. For local development, the six-digit verification code and link are written
   to the Account API log. The database stores only its SHA-256 hash. A code is
   valid for 15 minutes and has a five-attempt limit.
4. `/verify-email` confirms the code in PostgreSQL and sets `emailVerified` in
   Keycloak.
5. `/login` authenticates through Keycloak. Edge keeps access and refresh
   tokens in `HttpOnly`, `SameSite=Lax` cookies; browser code never receives or
   stores the tokens.
6. `/account` loads the private profile through `GET /bff/v1/account`. Edge
   refreshes an expired access token before forwarding the request.

## Public BFF API

| Method | Path | Purpose |
|---|---|---|
| `POST` | `/bff/v1/auth/register` | Create an account and issue a verification code |
| `POST` | `/bff/v1/auth/verify-email` | Confirm a six-digit code |
| `POST` | `/bff/v1/auth/email-verification/resend` | Issue a new code after the cooldown |
| `POST` | `/bff/v1/auth/login` | Start an HttpOnly-cookie session |
| `POST` | `/bff/v1/auth/logout` | Revoke and clear the session |
| `GET` | `/bff/v1/account` | Read the current account |
| `GET` | `/bff/v1/session` | Session/account alias for future UI composition |

The Account Service exposes corresponding endpoints below `/api/v1`. Its login
and refresh token responses are intended only for the private Edge network.

## Local run

1. Start PostgreSQL and Keycloak with Docker Compose. A new Keycloak data volume
   is required after changing the imported realm because realm imports are not
   reapplied to an existing realm automatically.
2. Start `InspireAlways.Account.Api` on `http://localhost:5101`.
3. Start `InspireAlways.Edge.Api` on `http://localhost:5000`.
4. Start `InspireAlways.Web` on `http://localhost:3001` with
   `NEXT_PUBLIC_API_BASE_URL=http://localhost:5000`. The home feed can continue
   using mocks; account and authentication calls always use the BFF.

Configuration can be overridden with standard ASP.NET Core environment keys:
`ConnectionStrings__AccountDb`, `Keycloak__BaseUrl`, `Keycloak__Authority`, and
`Keycloak__ClientSecret`. In a non-development environment, use HTTPS and a
real secret manager.

## Email delivery seam

`IVerificationMessageSender` is the delivery boundary. The current
`DevelopmentVerificationMessageSender` logs the local code. Replacing it with a
Notification Service or email-provider implementation does not change the
registration or verification API contracts.
