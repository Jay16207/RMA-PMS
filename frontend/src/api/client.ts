/// <reference types="vite/client" />
import createClient, { type Middleware } from 'openapi-fetch';
import type { paths } from './schema';

export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  instance?: string;
  errors?: Record<string, string[]>;
}

export const API_BASE_URL = (import.meta.env.VITE_API_BASE_URL as string | undefined)?.replace(/\/+$/, '') ?? '';

type ForbiddenListener = (detail: string) => void;
const forbiddenListeners = new Set<ForbiddenListener>();

export function subscribeForbidden(listener: ForbiddenListener): () => void {
  forbiddenListeners.add(listener);
  return () => forbiddenListeners.delete(listener);
}

async function handleResponseStatus(response: Response, requestUrl: string): Promise<void> {
  if (response.status === 401) {
    const pathname = new URL(requestUrl, window.location.origin).pathname;
    const isAuthCheck = pathname === '/api/v1/auth/me' || pathname === '/api/v1/auth/login';
    if (!isAuthCheck && window.location.pathname !== '/login') {
      window.location.assign('/login');
    }
  } else if (response.status === 403) {
    let detail = 'You do not have permission to perform this action.';
    try {
      const clone = response.clone();
      const body = (await clone.json()) as ProblemDetails;
      if (body?.detail) detail = body.detail;
    } catch {
      // Ignore parse failures
    }
    forbiddenListeners.forEach((fn) => fn(detail));
  }
}

const authMiddleware: Middleware = {
  async onResponse({ response, request }) {
    await handleResponseStatus(response, request.url);
    return response;
  },
};

export const apiClient = createClient<paths>({
  baseUrl: API_BASE_URL,
  credentials: 'include',
});

apiClient.use(authMiddleware);

export async function apiFetch(path: string, init: RequestInit = {}): Promise<Response> {
  const target = path.startsWith('http') ? path : `${API_BASE_URL}${path}`;
  const response = await fetch(target, {
    ...init,
    credentials: 'include',
  });
  await handleResponseStatus(response, target);
  return response;
}

export function extractProblemMessage(error: unknown, fallback = 'Request failed'): string {
  if (!error || typeof error !== 'object') return fallback;
  const problem = error as ProblemDetails;
  if (problem.detail) return problem.detail;
  if (problem.title) return problem.title;
  if (problem.errors) {
    const firstKey = Object.keys(problem.errors)[0];
    if (firstKey && problem.errors[firstKey]?.length) {
      return `${firstKey}: ${problem.errors[firstKey][0]}`;
    }
  }
  return fallback;
}
