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
    const isAuthFlow =
      pathname === '/api/v1/auth/me' ||
      pathname === '/api/v1/auth/login' ||
      pathname === '/api/v1/auth/mfa/verify';
    if (!isAuthFlow && window.location.pathname !== '/login') {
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

export function resolveApiUrl(path: string): string {
  return path.startsWith('http') ? path : `${API_BASE_URL}${path}`;
}

export async function apiFetch(path: string, init: RequestInit = {}): Promise<Response> {
  const target = resolveApiUrl(path);
  const response = await fetch(target, {
    ...init,
    credentials: 'include',
  });
  await handleResponseStatus(response, target);
  return response;
}

export async function apiJson<T>(path: string, init: RequestInit = {}, fallbackError = 'Request failed'): Promise<T> {
  const headers = new Headers(init.headers);
  if (typeof init.body === 'string' && !headers.has('Content-Type')) {
    headers.set('Content-Type', 'application/json');
  }
  const res = await apiFetch(path, { ...init, headers });
  if (!res.ok) {
    const errBody = await res.json().catch(() => null);
    throw new Error(extractProblemMessage(errBody, `${fallbackError} (${res.status})`));
  }
  if (res.status === 204) return undefined as T;
  return (await res.json()) as T;
}

export async function downloadFile(path: string, filename: string, init?: RequestInit): Promise<void> {
  const res = await apiFetch(path, init);
  if (!res.ok) {
    const errBody = await res.json().catch(() => null);
    throw new Error(extractProblemMessage(errBody, 'Download failed or access denied.'));
  }
  const blob = await res.blob();
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = filename;
  a.click();
  URL.revokeObjectURL(url);
}

export function openApiPath(path: string): void {
  window.open(resolveApiUrl(path), '_blank', 'noopener');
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
