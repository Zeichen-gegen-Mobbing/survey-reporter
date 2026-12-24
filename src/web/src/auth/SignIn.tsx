import { useEffect, useMemo, useState } from 'react';
import { createApiClient, type ApiClient } from '../api/client';
import { RedirectingError, type Account, type Auth } from './auth';

type ViewState =
  | { status: 'loading' }
  | { status: 'signedOut' }
  | { status: 'allowed'; name: string }
  /** username is unknown if the identity provider refused the sign-in. */
  | { status: 'denied'; username?: string }
  | { status: 'signInFailed' }
  | { status: 'apiUnreachable' };

// The account is the user's own sign-in name, shown only to them (never logged).
const deniedMessage = (username?: string) =>
  `Dein Konto ${username ? `${username} ` : ''}ist nicht für die Umfrageauswertung freigeschaltet. Wende dich an die IT, um freigeschaltet zu werden.`;
const signInFailedMessage =
  'Die Anmeldung hat nicht geklappt. Versuche es später noch einmal.';
const apiUnreachableMessage =
  'Die Umfrageauswertung ist gerade nicht erreichbar. Versuche es später noch einmal.';

async function checkAccess(
  client: ApiClient,
  account: Account,
): Promise<ViewState> {
  try {
    const { response } = await client.GET('/access');
    if (response.status === 204) {
      return { status: 'allowed', name: account.name };
    }
    if (response.status === 403) {
      return { status: 'denied', username: account.username };
    }
    // 401: the API didn't accept the token, so the sign-in didn't work. Anything else is a problem of the API.
    return {
      status: response.status === 401 ? 'signInFailed' : 'apiUnreachable',
    };
  } catch (error) {
    // A redirect to the sign-in page is under way: keep loading instead of flashing an error.
    return error instanceof RedirectingError
      ? { status: 'loading' }
      : { status: 'apiUnreachable' };
  }
}

/** Sign-in with the work account and the access check against the API. */
export function SignIn({ auth, client }: { auth: Auth; client?: ApiClient }) {
  const api = useMemo(
    () =>
      client ??
      createApiClient(undefined, undefined, () => auth.getAccessToken()),
    [auth, client],
  );
  const [view, setView] = useState<ViewState>({ status: 'loading' });

  useEffect(() => {
    let active = true;
    const load = async () => {
      const session = await auth.start();
      const next =
        session.status === 'signedIn'
          ? await checkAccess(api, session.account)
          : session.status === 'error'
            ? ({ status: 'signInFailed' } as const)
            : session;
      if (active) {
        setView(next);
      }
    };
    void load();
    return () => {
      active = false;
    };
  }, [auth, api]);

  const signOut = (
    <button type="button" onClick={() => void auth.signOut()}>
      Abmelden
    </button>
  );

  return (
    <>
      {view.status === 'loading' && <p>Wird geladen …</p>}
      {view.status === 'signedOut' && (
        <>
          <p>Bitte melde dich mit deinem Arbeitskonto an.</p>
          <button type="button" onClick={() => void auth.signIn()}>
            Anmelden
          </button>
        </>
      )}
      {view.status === 'allowed' && (
        <>
          <p>Angemeldet als {view.name}</p>
          {signOut}
        </>
      )}
      {view.status === 'denied' && (
        <>
          <p role="alert">{deniedMessage(view.username)}</p>
          {signOut}
        </>
      )}
      {view.status === 'signInFailed' && (
        <>
          <p role="alert">{signInFailedMessage}</p>
          {signOut}
        </>
      )}
      {view.status === 'apiUnreachable' && (
        <>
          <p role="alert">{apiUnreachableMessage}</p>
          {signOut}
        </>
      )}
    </>
  );
}
