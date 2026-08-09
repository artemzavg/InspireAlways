import { mockHome } from "./mock-data";
import type { ApiProblem, HomeResponse } from "./types";

const API_BASE_URL = (process.env.NEXT_PUBLIC_API_BASE_URL ?? "").replace(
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
  const response = await fetch(`${API_BASE_URL}${path}`, {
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

  return response.json() as Promise<T>;
}

export const api = {
  async home(signal?: AbortSignal): Promise<HomeResponse> {
    if (USE_MOCKS) {
      await new Promise((resolve) => setTimeout(resolve, 450));
      return mockHome;
    }

    return request<HomeResponse>("/bff/v1/home", { signal });
  },
};
