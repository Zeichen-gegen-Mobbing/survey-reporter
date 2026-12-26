import { useEffect, useState, type ReactNode } from 'react';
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

  useEffect(() => {
    let active = true;
    void auth.start().then((session) => {
      if (active) {
        setView(session);
      }
    });
    return () => {
      active = false;
    };
  }, [auth]);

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
          {signOut}
        </>
      )}
    </>
  );
}
