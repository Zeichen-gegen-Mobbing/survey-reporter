import {
  AuthError,
  InteractionRequiredAuthError,
  type AccountInfo,
  type AuthenticationResult,
  type IPublicClientApplication,
} from '@azure/msal-browser';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { RedirectingError } from './auth';
import { createMsalAuth } from './msalAuth';

const apiScope = 'api://[API_CLIENT_ID]/access_as_user';

// Synthetic account.
const account = {
  homeAccountId: 'home',
  environment: 'login.example.invalid',
  tenantId: '[TENANT_ID]',
  username: 'user@example.invalid',
  localAccountId: 'local',
  name: '[NAME]',
} as AccountInfo;

function fakeClient(overrides: Partial<IPublicClientApplication> = {}) {
  let active: AccountInfo | null = null;
  const client = {
    initialize: vi.fn(() => Promise.resolve()),
    handleRedirectPromise: vi.fn(() => Promise.resolve(null)),
    getAllAccounts: vi.fn(() => []),
    getActiveAccount: vi.fn(() => active),
    setActiveAccount: vi.fn((value: AccountInfo | null) => {
      active = value;
    }),
    loginRedirect: vi.fn(() => Promise.resolve()),
    logoutRedirect: vi.fn(() => Promise.resolve()),
    acquireTokenSilent: vi.fn(() =>
      Promise.resolve({
        accessToken: '[ACCESS_TOKEN]',
      } as AuthenticationResult),
    ),
    acquireTokenRedirect: vi.fn(() => Promise.resolve()),
    ...overrides,
  };
  return client as typeof client & IPublicClientApplication;
}

describe('createMsalAuth', () => {
  beforeEach(() => sessionStorage.clear());

  it('is signed out without an account', async () => {
    const auth = createMsalAuth(fakeClient(), apiScope);

    expect(await auth.start()).toEqual({ status: 'signedOut' });
  });

  it('is signed in after returning from the sign-in page', async () => {
    const client = fakeClient({
      handleRedirectPromise: vi.fn(() =>
        Promise.resolve({ account } as AuthenticationResult),
      ),
    });
    const auth = createMsalAuth(client, apiScope);

    expect(await auth.start()).toEqual({
      status: 'signedIn',
      account: { name: '[NAME]', username: 'user@example.invalid' },
    });
    expect(client.setActiveAccount).toHaveBeenCalledWith(account);
  });

  it('is signed in with an account from an earlier sign-in', async () => {
    const auth = createMsalAuth(
      fakeClient({ getAllAccounts: vi.fn(() => [account]) }),
      apiScope,
    );

    expect(await auth.start()).toEqual({
      status: 'signedIn',
      account: { name: '[NAME]', username: 'user@example.invalid' },
    });
  });

  it('uses the user name if the account has no display name', async () => {
    const auth = createMsalAuth(
      fakeClient({
        getAllAccounts: vi.fn(() => [{ ...account, name: undefined }]),
      }),
      apiScope,
    );

    expect(await auth.start()).toEqual({
      status: 'signedIn',
      account: {
        name: 'user@example.invalid',
        username: 'user@example.invalid',
      },
    });
  });

  it('is denied if the user is not assigned to the app', async () => {
    const auth = createMsalAuth(
      fakeClient({
        handleRedirectPromise: vi.fn(() =>
          Promise.reject(
            new AuthError('access_denied', 'AADSTS50105: not assigned'),
          ),
        ),
      }),
      apiScope,
    );

    expect(await auth.start()).toEqual({ status: 'denied' });
  });

  it('reports other sign-in errors', async () => {
    const auth = createMsalAuth(
      fakeClient({
        handleRedirectPromise: vi.fn(() =>
          Promise.reject(new AuthError('server_error', 'failed')),
        ),
      }),
      apiScope,
    );

    expect(await auth.start()).toEqual({ status: 'error' });
  });

  it('signs in with a redirect and asks for the API scope', async () => {
    const client = fakeClient();
    const auth = createMsalAuth(client, apiScope);

    await auth.signIn();

    expect(client.loginRedirect).toHaveBeenCalledWith({ scopes: [apiScope] });
  });

  it('gets an access token for the API without interaction', async () => {
    const client = fakeClient({ getAllAccounts: vi.fn(() => [account]) });
    const auth = createMsalAuth(client, apiScope);
    await auth.start();

    expect(await auth.getAccessToken()).toBe('[ACCESS_TOKEN]');
    expect(client.acquireTokenSilent).toHaveBeenCalledWith({
      scopes: [apiScope],
      account,
    });
  });

  it('redirects to the sign-in page if a token needs interaction', async () => {
    const client = fakeClient({
      getAllAccounts: vi.fn(() => [account]),
      acquireTokenSilent: vi.fn(() =>
        Promise.reject(
          new InteractionRequiredAuthError(
            'interaction_required',
            'interaction required',
          ),
        ),
      ),
    });
    const auth = createMsalAuth(client, apiScope);
    await auth.start();

    await expect(auth.getAccessToken()).rejects.toBeInstanceOf(
      RedirectingError,
    );
    expect(client.acquireTokenRedirect).toHaveBeenCalledWith({
      scopes: [apiScope],
      account,
    });
  });

  it('signs out the active account', async () => {
    const client = fakeClient({ getAllAccounts: vi.fn(() => [account]) });
    const auth = createMsalAuth(client, apiScope);
    await auth.start();

    await auth.signOut();

    expect(client.logoutRedirect).toHaveBeenCalledWith({ account });
  });

  it('remembers after a reload that the user logged out', async () => {
    const client = fakeClient({ getAllAccounts: vi.fn(() => [account]) });
    await createMsalAuth(client, apiScope).signOut();

    const reloaded = createMsalAuth(fakeClient(), apiScope);

    expect(await reloaded.start()).toEqual({ status: 'loggedOut' });
  });

  it('remembers after a reload that the logout failed', async () => {
    const client = fakeClient({
      logoutRedirect: vi.fn(() => Promise.reject(new Error('offline'))),
    });
    await expect(createMsalAuth(client, apiScope).signOut()).rejects.toThrow();

    const reloaded = createMsalAuth(fakeClient(), apiScope);

    expect(await reloaded.start()).toEqual({ status: 'logoutFailed' });
  });

  it('forgets the logout after the next sign-in', async () => {
    await createMsalAuth(fakeClient(), apiScope).signOut();
    await createMsalAuth(
      fakeClient({ getAllAccounts: vi.fn(() => [account]) }),
      apiScope,
    ).start();

    const expired = createMsalAuth(fakeClient(), apiScope);

    expect(await expired.start()).toEqual({ status: 'signedOut' });
  });
});
