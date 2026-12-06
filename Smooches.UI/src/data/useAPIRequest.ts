import { useCallback } from 'react';
import { authHeader } from '../auth/session';

// .NET API base, e.g. http://localhost:5221/api. Every call carries the signed-in
// user's Entra access token; the API derives identity from it, never from the URL.
const baseUrl = import.meta.env.VITE_API_BASE_URL;

interface RequestOptions {
  successMessage?: string;
  errorMessage?: string;
}

export function useAPIRequest() {
  const get = useCallback(async <T>(url: string): Promise<T> => {
    try {
      const response = await fetch(`${baseUrl}${url}`, {
        method: 'GET',
        headers: { 'Content-Type': 'application/json', ...(await authHeader()) },
      });
      if (!response.ok) {
        throw new Error('Network response was not ok');
      }
      return (await response.json()) as T;
    } catch (error) {
      console.error('Fetch error:', error);
      throw error;
    }
  }, []);

  const send = useCallback(
    async <T>(
      method: 'POST' | 'PUT' | 'PATCH' | 'DELETE',
      url: string,
      body?: unknown,
      options?: RequestOptions,
    ): Promise<T> => {
      try {
        const response = await fetch(`${baseUrl}${url}`, {
          method,
          headers: { 'Content-Type': 'application/json', ...(await authHeader()) },
          ...(body !== undefined ? { body: JSON.stringify(body) } : {}),
        });
        if (!response.ok) {
          throw new Error(options?.errorMessage || 'Network response was not ok');
        }
        const result =
          response.status === 204 ? ({} as T) : ((await response.json()) as T);
        if (options?.successMessage) {
          console.log(options.successMessage);
        }
        return result;
      } catch (error) {
        console.error('Fetch error:', error);
        throw error;
      }
    },
    [],
  );

  const post = useCallback(
    <T>(url: string, body?: unknown, options?: RequestOptions) => send<T>('POST', url, body, options),
    [send],
  );
  const put = useCallback(
    <T>(url: string, body?: unknown, options?: RequestOptions) => send<T>('PUT', url, body, options),
    [send],
  );
  const patch = useCallback(
    <T>(url: string, body?: unknown, options?: RequestOptions) =>
      send<T>('PATCH', url, body, options),
    [send],
  );
  const del = useCallback(
    <T>(url: string, options?: RequestOptions) => send<T>('DELETE', url, undefined, options),
    [send],
  );

  return { get, post, put, patch, del };
}
