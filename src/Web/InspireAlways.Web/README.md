# Inspire Always Web

React 19 + TypeScript frontend for Inspire Always. The UI talks only to the
Edge/BFF and uses secure cookies (`credentials: include`) instead of storing
access tokens in browser storage.

## Local development

1. Copy `.env.example` to `.env.local`.
2. Run `npm install`.
3. Run `npm run dev`.

Mock data is enabled by default. Set `NEXT_PUBLIC_USE_MOCKS=false` and point
`NEXT_PUBLIC_API_BASE_URL` at the Edge service to use the backend.

## Integration point

The typed API client lives in `lib/api`. The starter home screen expects
`GET /bff/v1/home` to return `HomeResponse` from `lib/api/types.ts`.
