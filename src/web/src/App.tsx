import CssBaseline from '@mui/material/CssBaseline';
import { ThemeProvider } from '@mui/material/styles';
import { useMemo } from 'react';
import { BrowserRouter } from 'react-router';
import { createApiClient, type ApiClient } from './api/client';
import type { Auth } from './auth/auth';
import { SignIn } from './auth/SignIn';
import { Classes } from './classes/Classes';
import { theme } from './theme';

export function App({ auth, client }: { auth: Auth; client?: ApiClient }) {
  const api = useMemo(
    () =>
      client ??
      createApiClient(undefined, undefined, () => auth.getAccessToken()),
    [auth, client],
  );

  return (
    <ThemeProvider theme={theme}>
      <CssBaseline />
      <SignIn auth={auth}>
        <BrowserRouter>
          <Classes client={api} />
        </BrowserRouter>
      </SignIn>
    </ThemeProvider>
  );
}
