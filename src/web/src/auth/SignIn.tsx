import Button from '@mui/material/Button';
import LinearProgress from '@mui/material/LinearProgress';
import Paper from '@mui/material/Paper';
import Typography from '@mui/material/Typography';
import { useCallback, useEffect, useState, type ReactNode } from 'react';
import { Page } from '../Page';
import type { Auth, SessionState } from './auth';
import {
  deniedMessage,
  signInFailedMessage,
  signOutFailedMessage,
} from './messages';

type ViewState =
  { status: 'loading' } | { status: 'logoutFailed' } | SessionState;

function Notice({ children }: { children: ReactNode }) {
  return (
    <Paper
      variant="outlined"
      sx={{ maxWidth: 480, mx: 'auto', mt: { sm: 6 }, p: { xs: 3, sm: 4 } }}
    >
      {children}
    </Paper>
  );
}

function NoticeHeading({ children }: { children: ReactNode }) {
  return (
    <Typography
      component="h2"
      variant="h5"
      sx={{ fontWeight: 700 }}
      gutterBottom
    >
      {children}
    </Typography>
  );
}

/**
 * Sign-in with the work account. Shows the children to the signed-in user. Whether the user may use the app is
 * decided by the API, so the children handle its 401 and 403.
 */
export function SignIn({
  auth,
  children,
}: {
  auth: Auth;
  children: ReactNode;
}) {
  const [view, setView] = useState<ViewState>({ status: 'loading' });

  const signIn = useCallback(() => {
    setView({ status: 'signedOut' });
    auth.signIn().catch(() => setView({ status: 'error' }));
  }, [auth]);
  const signOut = () => {
    auth.signOut().catch(() => setView({ status: 'logoutFailed' }));
  };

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

  const signedIn = view.status === 'signedIn';
  useEffect(() => {
    if (!signedIn) {
      return;
    }
    // After a logout, the browser's back button can restore this page with the answers still on it. Only a
    // reload checks the session: the restored MSAL client still returns the account of the earlier sign-in.
    const reload = (event: PageTransitionEvent) => {
      if (event.persisted) {
        setView({ status: 'loading' });
        window.location.reload();
      }
    };
    window.addEventListener('pageshow', reload);
    return () => window.removeEventListener('pageshow', reload);
  }, [signedIn]);

  switch (view.status) {
    case 'loading':
      return (
        <Page>
          <p>Wird geladen …</p>
        </Page>
      );
    case 'signedIn':
      return (
        <Page account={view.account} onSignOut={signOut}>
          {children}
        </Page>
      );
    case 'signedOut':
      return (
        <Page>
          <Notice>
            <Typography role="status" sx={{ mb: 3 }}>
              Du wirst zur Anmeldung weitergeleitet …
            </Typography>
            <LinearProgress aria-hidden />
          </Notice>
        </Page>
      );
    case 'loggedOut':
      return (
        <Page>
          <Notice>
            <NoticeHeading>Du bist abgemeldet</NoticeHeading>
            <Button variant="contained" onClick={signIn} sx={{ mt: 2 }}>
              Anmelden
            </Button>
          </Notice>
        </Page>
      );
    case 'denied':
      return (
        <Page onSignOut={signOut}>
          <Notice>
            <div role="alert">
              <NoticeHeading>Kein Zugriff</NoticeHeading>
              <Typography>{deniedMessage}</Typography>
            </div>
          </Notice>
        </Page>
      );
    case 'logoutFailed':
      return (
        <Page>
          <Notice>
            <div role="alert">
              <NoticeHeading>Abmeldung fehlgeschlagen</NoticeHeading>
              <Typography>{signOutFailedMessage}</Typography>
            </div>
            <Button variant="contained" onClick={signOut} sx={{ mt: 3 }}>
              Erneut abmelden
            </Button>
          </Notice>
        </Page>
      );
    case 'error':
      return (
        <Page>
          <Notice>
            <div role="alert">
              <NoticeHeading>Anmeldung fehlgeschlagen</NoticeHeading>
              <Typography>{signInFailedMessage}</Typography>
            </div>
            <Button variant="contained" onClick={signIn} sx={{ mt: 3 }}>
              Erneut anmelden
            </Button>
          </Notice>
        </Page>
      );
  }
}
