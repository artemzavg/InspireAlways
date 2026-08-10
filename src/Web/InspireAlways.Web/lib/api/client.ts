import { mockHome } from "./mock-data";
import type {
  Account,
  ApiProblem,
  CreatorActivation,
  CreateSubscriptionTierInput,
  CreatorDashboard,
  HomeResponse,
  LoginResponse,
  Membership,
  PublicCreatorProfile,
  RegisterAccountInput,
  RegisterAccountResponse,
} from "./types";

const CONFIGURED_API_BASE_URL = (process.env.NEXT_PUBLIC_API_BASE_URL ?? "").replace(
  /\/$/,
  "",
);
const USE_MOCKS = process.env.NEXT_PUBLIC_USE_MOCKS !== "false";

export class ApiError extends Error {
  constructor(
    message: string,
    readonly status: number,
    readonly problem?: ApiProblem,
  ) {
    super(message);
    this.name = "ApiError";
  }
}

async function request<T>(path: string, init: RequestInit = {}): Promise<T> {
  const response = await fetch(`${resolveApiBaseUrl()}${path}`, {
    ...init,
    credentials: "include",
    headers: {
      Accept: "application/json",
      ...init.headers,
    },
  });

  if (!response.ok) {
    const problem = (await response.json().catch(() => undefined)) as
      | ApiProblem
      | undefined;
    throw new ApiError(
      problem?.detail ?? problem?.title ?? "Не удалось выполнить запрос",
      response.status,
      problem,
    );
  }

  if (response.status === 204) {
    return undefined as T;
  }

  return response.json() as Promise<T>;
}

function resolveApiBaseUrl(): string {
  if (CONFIGURED_API_BASE_URL) {
    return CONFIGURED_API_BASE_URL;
  }

  if (typeof window === "undefined") {
    return "";
  }

  if (window.location.hostname === "localhost") {
    return "http://localhost:5000";
  }

  if (window.location.hostname === "127.0.0.1") {
    return "http://127.0.0.1:5000";
  }

  return "";
}

function jsonRequest<T>(path: string, body: unknown): Promise<T> {
  return request<T>(path, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(body),
  });
}

export const api = {
  async home(signal?: AbortSignal): Promise<HomeResponse> {
    if (USE_MOCKS) {
      await new Promise((resolve) => setTimeout(resolve, 450));
      return mockHome;
    }

    return request<HomeResponse>("/bff/v1/home", { signal });
  },
  register(input: RegisterAccountInput): Promise<RegisterAccountResponse> {
    return jsonRequest<RegisterAccountResponse>("/bff/v1/auth/register", input);
  },
  verifyEmail(accountId: string, code: string): Promise<Account> {
    return jsonRequest<Account>("/bff/v1/auth/verify-email", { accountId, code });
  },
  resendVerification(accountId: string): Promise<{ verificationExpiresAt: string }> {
    return jsonRequest<{ verificationExpiresAt: string }>(
      "/bff/v1/auth/email-verification/resend",
      { accountId },
    );
  },
  login(email: string, password: string): Promise<LoginResponse> {
    return jsonRequest<LoginResponse>("/bff/v1/auth/login", { email, password });
  },
  account(signal?: AbortSignal): Promise<Account> {
    return request<Account>("/bff/v1/account", { signal });
  },
  creatorDashboard(signal?: AbortSignal): Promise<CreatorDashboard> {
    return request<CreatorDashboard>("/bff/v1/creators/me", { signal });
  },
  activateCreator(): Promise<CreatorActivation> {
    return request<CreatorActivation>("/bff/v1/creators/me/activate", {
      method: "POST",
    });
  },
  createSubscriptionTier(input: CreateSubscriptionTierInput) {
    return jsonRequest<CreatorDashboard["tiers"][number]>(
      "/bff/v1/creators/me/tiers",
      input,
    );
  },
  publicCreator(creatorId: string, signal?: AbortSignal): Promise<PublicCreatorProfile> {
    return request<PublicCreatorProfile>(`/bff/v1/creators/${encodeURIComponent(creatorId)}`, { signal });
  },
  subscribe(tierId: string): Promise<Membership> {
    return jsonRequest<Membership>("/bff/v1/memberships", { tierId });
  },
  logout(): Promise<void> {
    return jsonRequest<void>("/bff/v1/auth/logout", {});
  },
};
