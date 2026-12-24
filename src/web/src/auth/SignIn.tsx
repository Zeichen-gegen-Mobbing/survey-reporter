import { useEffect, useMemo, useState } from 'react';
import { createApiClient, type ApiClient } from '../api/client';
import { RedirectingError, type Auth } from './auth';

type ViewState =
  | { status: 'loading' }
  | { status: 'signedOut' }
  | { status: 'allowed'; name: string }
  | { status: 'denied' }
  | { status: 'error' };

const deniedMessage =
  'Ihr Konto ist nicht für die Umfrageauswertung freigeschaltet. Bitte wenden Sie sich an die Administration von Zeichen gegen Mobbing.';
const errorMessage =
  'Die Anmeldung ist fehlgeschlagen oder die API ist nicht erreichbar. Bitte versuchen Sie es später erneut.';

async function checkAccess(
  client: ApiClient,
  name: string,
): Promise<ViewState> {
  try {
    const { response } = await client.GET('/access');
    if (response.status === 204) {
      return { status: 'allowed', name };
    }
    return { status: response.status === 403 ? 'denied' : 'error' };
  } catch (error) {
    // A redirect to the sign-in page is under way: keep loading instead of flashing an error.
    return error instanceof RedirectingError
      ? { status: 'loading' }
      : { status: 'error' };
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
          ? await checkAccess(api, session.account.name)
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
          <p>Bitte melden Sie sich mit Ihrem Arbeitskonto an.</p>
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
          <p role="alert">{deniedMessage}</p>
          {signOut}
        </>
      )}
      {view.status === 'error' && (
        <>
          <p role="alert">{errorMessage}</p>
          {signOut}
        </>
      )}
    </>
  );
}
