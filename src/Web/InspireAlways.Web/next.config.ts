import type { NextConfig } from "next";

const localApiBaseUrl =
  process.env.NEXT_PUBLIC_API_BASE_URL ??
  (process.env.NODE_ENV === "production" ? "" : "http://localhost:5000");

const nextConfig: NextConfig = {
  // vinext supports Next.js `env` entries in all of its child build
  // environments. Keeping the allow-list here makes values loaded from
  // .env.local available to browser code without exposing server secrets.
  env: {
    NEXT_PUBLIC_API_BASE_URL: localApiBaseUrl,
    NEXT_PUBLIC_USE_MOCKS: process.env.NEXT_PUBLIC_USE_MOCKS ?? "true",
  },
};

export default nextConfig;
