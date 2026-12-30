import {
  AuthError,
  InteractionRequiredAuthError,
  PublicClientApplication,
  type AccountInfo,
  type IPublicClientApplication,
} from '@azure/msal-browser';
import { RedirectingError, type Auth, type SessionState } from './auth';
import type { AuthConfig } from './config';

/** MSAL with redirects (no popups, which browsers often block) and the default session storage. */
export function createMsalClient(config: AuthConfig): IPublicClientApplication {
  return new PublicClientApplication({
    auth: {
      clientId: config.clientId,
      authority: config.authority,
      knownAuthorities: config.knownAuthorities,
      redirectUri: `${window.location.origin}/`,
      postLogoutRedirectUri: `${window.location.origin}/`,
    },
  });
}

function toSession(account: AccountInfo): SessionState {
  return {
    status: 'signedIn',
    account: {
      name: account.name || account.username,
      username: account.username,
    },
  };
}

/** Entra ID refuses a token to users who are not assigned to the API (AADSTS50105). */
function isAccessDenied(error: unknown): boolean {
  return (
    error instanceof AuthError &&
    (error.errorCode === 'access_denied' ||
      error.errorMessage.includes('AADSTS50105'))
  );
}

const loggedOutKey = 'survey-reporter.logged-out';

export function createMsalAuth(
  client: IPublicClientApplication,
  apiScope: string,
): Auth {
  const scopes = [apiScope];

  const account = () => {
    const active = client.getActiveAccount();
    if (active) {
      return active;
    }
    const [first] = client.getAllAccounts();
    if (first) {
      client.setActiveAccount(first);
    }
    return first ?? null;
  };

  return {
    async start() {
      try {
        await client.initialize();
        const result = await client.handleRedirectPromise();
        if (result?.account) {
          client.setActiveAccount(result.account);
        }
        const current = result?.account ?? account();
        if (current) {
          sessionStorage.removeItem(loggedOutKey);
          return toSession(current);
        }
        return {
          status: sessionStorage.getItem(loggedOutKey)
            ? 'loggedOut'
            : 'signedOut',
        };
      } catch (error) {
        return { status: isAccessDenied(error) ? 'denied' : 'error' };
      }
    },

    async signIn() {
      await client.loginRedirect({ scopes });
    },

    async signOut() {
      sessionStorage.setItem(loggedOutKey, 'true');
      await client.logoutRedirect({ account: account() });
    },

    async getAccessToken() {
      const current = account();
      if (!current) {
        throw new Error('Not signed in.');
      }
      try {
        const result = await client.acquireTokenSilent({
          scopes,
          account: current,
        });
        return result.accessToken;
      } catch (error) {
        if (error instanceof InteractionRequiredAuthError) {
          await client.acquireTokenRedirect({ scopes, account: current });
          throw new RedirectingError();
        }
        throw error;
      }
    },
  };
}
