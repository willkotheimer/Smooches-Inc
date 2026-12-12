import { authHeader } from '../../auth/session';

// .NET API base, e.g. http://localhost:5221/api. Used by the session bootstrap in <App>;
// components go through the React Query hooks in src/data/ instead.
const baseUrl = import.meta.env.VITE_API_BASE_URL;

type Method = 'GET' | 'POST' | 'PUT' | 'PATCH' | 'DELETE';

/** Thin authenticated fetch wrapper: every call carries the signed-in user's access token. */
export async function apiRequest<T>(
  endpoint: string,
  method: Method = 'GET',
  body?: unknown,
): Promise<T> {
  const response = await fetch(`${baseUrl}${endpoint}`, {
    method,
    headers: {
      'Content-Type': 'application/json',
      Accept: 'application/json',
      ...(await authHeader()),
    },
    ...(body !== undefined ? { body: JSON.stringify(body) } : {}),
  });

  if (!response.ok) {
    const text = await response.text();
    throw new Error(text || `Request failed with status ${response.status}`);
  }

  if (response.status === 204) {
    return {} as T;
  }

  return (await response.json()) as T;
}
