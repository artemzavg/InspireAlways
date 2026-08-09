# Inspire Always Web

React 19 + TypeScript frontend for Inspire Always. The UI talks only to the
Edge/BFF and uses secure cookies (`credentials: include`) instead of storing
access tokens in browser storage.

## Local development

1. Copy `.env.example` to `.env.local`.
2. Run `npm install`.
3. Run `npm run dev`.

vinext loads `.env.local`, and `next.config.ts` explicitly exposes only the two
public frontend variables to its client build. In development,
`NEXT_PUBLIC_API_BASE_URL` defaults to `http://localhost:5000`, so the account
flow works with the standard Edge launch profile even before an env file is
created.

The installed vinext beta may omit public variables from a child client bundle.
For that case the API client also resolves `localhost` and `127.0.0.1` to the
Edge port `5000` at runtime. Non-local deployments still require an explicit
`NEXT_PUBLIC_API_BASE_URL` or use same-origin requests.

Mock home data is enabled by default. Set `NEXT_PUBLIC_USE_MOCKS=false` to use
the backend for the home feed as well.

The registration, email verification, login, logout, and account pages always
talk to the Edge/BFF even while the starter home feed is using mock data. Open
`/register`, `/login`, or `/account` to use the account flow.

## Integration point

The typed API client lives in `lib/api`. The starter home screen expects
`GET /bff/v1/home` to return `HomeResponse` from `lib/api/types.ts`.

The account flow uses `/bff/v1/auth/*`, `/bff/v1/account`, and secure cookies.
Access and refresh tokens are never exposed to frontend JavaScript.
