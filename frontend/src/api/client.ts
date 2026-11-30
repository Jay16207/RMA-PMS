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

type ForbiddenListener = (detail: string) => void;
const forbiddenListeners = new Set<ForbiddenListener>();

export function subscribeForbidden(listener: ForbiddenListener): () => void {
  forbiddenListeners.add(listener);
  return () => forbiddenListeners.delete(listener);
}

const authMiddleware: Middleware = {
  async onResponse({ response, request }) {
    if (response.status === 401) {
      const url = new URL(request.url, window.location.origin);
      const isAuthCheck = url.pathname === '/api/v1/auth/me' || url.pathname === '/api/v1/auth/login';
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
    return response;
  },
};

export const apiClient = createClient<paths>({
  baseUrl: '',
  credentials: 'include',
});

apiClient.use(authMiddleware);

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
