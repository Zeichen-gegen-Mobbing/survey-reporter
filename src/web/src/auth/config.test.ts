import { describe, expect, it } from 'vitest';
import { readAuthConfig } from './config';

// Synthetic placeholder values only.
const complete = {
  VITE_AUTH_AUTHORITY: 'https://login.example.invalid/[TENANT_ID]',
  VITE_AUTH_CLIENT_ID: '[WEB_CLIENT_ID]',
  VITE_AUTH_API_SCOPE: 'api://[API_CLIENT_ID]/access_as_user',
};

describe('readAuthConfig', () => {
  it('reads the public sign-in settings', () => {
    expect(readAuthConfig(complete)).toEqual({
      authority: 'https://login.example.invalid/[TENANT_ID]',
      clientId: '[WEB_CLIENT_ID]',
      apiScope: 'api://[API_CLIENT_ID]/access_as_user',
      knownAuthorities: [],
    });
  });

  it('reads extra known authorities for the local mock issuer', () => {
    expect(
      readAuthConfig({
        ...complete,
        VITE_AUTH_KNOWN_AUTHORITIES: 'localhost:5173, localhost',
      })?.knownAuthorities,
    ).toEqual(['localhost:5173', 'localhost']);
  });

  it.each([
    'VITE_AUTH_AUTHORITY',
    'VITE_AUTH_CLIENT_ID',
    'VITE_AUTH_API_SCOPE',
  ] as const)('is missing without %s', (name) => {
    expect(readAuthConfig({ ...complete, [name]: '' })).toBeNull();
    expect(readAuthConfig({ ...complete, [name]: undefined })).toBeNull();
  });
});
