import { useCallback, useEffect, useState, type ReactNode } from 'react';
import type { Account, Auth, SessionState } from './auth';
import { deniedMessage, signInFailedMessage } from './messages';

type ViewState = { status: 'loading' } | SessionState;

/**
 * Sign-in with the work account. Shows the children to the signed-in user. Whether the user may use the app is
 * decided by the API, so the children handle its 401 and 403.
 */
export function SignIn({
  auth,
  children,
}: {
  auth: Auth;
  children: (account: Account) => ReactNode;
}) {
  const [view, setView] = useState<ViewState>({ status: 'loading' });

  const signIn = useCallback(() => {
    setView({ status: 'signedOut' });
    auth.signIn().catch(() => setView({ status: 'error' }));
  }, [auth]);

  useEffect(() => {
    let active = true;
    void auth.start().then((session) => {
      if (!active) {
        return;
      }
      if (session.status === 'signedOut') {
        signIn();
      } else {
        setView(session);
      }
    });
    return () => {
      active = false;
    };
  }, [auth, signIn]);

  const signOut = (
    <button type="button" onClick={() => void auth.signOut()}>
      Abmelden
    </button>
  );

  return (
    <>
      {view.status === 'loading' && <p>Wird geladen …</p>}
      {view.status === 'signedOut' && (
        <p role="status">Du wirst zur Anmeldung weitergeleitet …</p>
      )}
      {view.status === 'loggedOut' && (
        <>
          <h2>Du bist abgemeldet</h2>
          <button type="button" onClick={signIn}>
            Anmelden
          </button>
        </>
      )}
      {view.status === 'signedIn' && (
        <>
          <p>Angemeldet als {view.account.name}</p>
          {signOut}
          {children(view.account)}
        </>
      )}
      {view.status === 'denied' && (
        <>
          <p role="alert">{deniedMessage()}</p>
          {signOut}
        </>
      )}
      {view.status === 'error' && (
        <>
          <p role="alert">{signInFailedMessage}</p>
          <button type="button" onClick={signIn}>
            Erneut anmelden
          </button>
        </>
      )}
    </>
  );
}
