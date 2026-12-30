export interface Account {
  name: string;
  /** The sign-in name, usually the email address. Shown only to the user, never logged. */
  username: string;
}

export type SessionState =
  | { status: 'signedIn'; account: Account }
  /** No session: the app forwards to the sign-in page. */
  | { status: 'signedOut' }
  /** The user logged out in this tab: the app waits until they want to sign in again. */
  | { status: 'loggedOut' }
  /** The Microsoft session may still exist: the user can try the logout again. */
  | { status: 'logoutFailed' }
  /** The user may not use the app (e.g. not assigned to the API). */
  | { status: 'denied' }
  | { status: 'error' };

/** Sign-in with the work account. The app uses it without knowing MSAL. */
export interface Auth {
  /** Completes a returning sign-in redirect and reports the session. */
  start(): Promise<SessionState>;
  signIn(): Promise<void>;
  signOut(): Promise<void>;
  /** Access token for the API. Redirects to the sign-in page if needed. */
  getAccessToken(): Promise<string>;
}

/** The browser is being redirected to the sign-in page; the page will reload. Not an error to show. */
export class RedirectingError extends Error {
  constructor() {
    super('Redirecting to the sign-in page.');
    this.name = 'RedirectingError';
  }
}
