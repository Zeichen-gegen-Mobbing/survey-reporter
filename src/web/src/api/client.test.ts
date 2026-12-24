import { describe, expect, it } from 'vitest';
import { createApiClient } from './client';

describe('createApiClient', () => {
  it('sends the access token as bearer token', async () => {
    const requests: Request[] = [];
    const client = createApiClient(
      'http://localhost/api',
      (request) => {
        requests.push(request);
        return Promise.resolve(new Response(null, { status: 204 }));
      },
      () => Promise.resolve('[ACCESS_TOKEN]'),
    );

    await client.GET('/classes');

    expect(requests[0]?.headers.get('Authorization')).toBe(
      'Bearer [ACCESS_TOKEN]',
    );
  });

  it('sends no token to anonymous endpoints without a token provider', async () => {
    const requests: Request[] = [];
    const client = createApiClient('http://localhost/api', (request) => {
      requests.push(request);
      return Promise.resolve(new Response(null, { status: 200 }));
    });

    await client.GET('/health');

    expect(requests[0]?.headers.has('Authorization')).toBe(false);
  });
});
