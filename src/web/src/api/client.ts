import createClient from 'openapi-fetch';
import type { paths } from './schema';

export type ApiClient = ReturnType<typeof createClient<paths>>;

// The API base URL is public configuration, never a secret (NFR-32).
const defaultBaseUrl: string = import.meta.env.VITE_API_BASE_URL ?? '/api';

/**
 * Client for the API. With getAccessToken, every request carries the user's access token.
 */
export function createApiClient(
  baseUrl: string = defaultBaseUrl,
  fetch?: (request: Request) => Promise<Response>,
  getAccessToken?: () => Promise<string>,
): ApiClient {
  const client = createClient<paths>({ baseUrl, fetch });
  if (getAccessToken) {
    client.use({
      async onRequest({ request }) {
        request.headers.set(
          'Authorization',
          `Bearer ${await getAccessToken()}`,
        );
        return request;
      },
    });
  }
  return client;
}
