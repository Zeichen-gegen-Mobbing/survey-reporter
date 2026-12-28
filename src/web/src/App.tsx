import Box from '@mui/material/Box';
import CssBaseline from '@mui/material/CssBaseline';
import { useMemo } from 'react';
import { BrowserRouter } from 'react-router';
import { createApiClient, type ApiClient } from './api/client';
import type { Auth } from './auth/auth';
import { SignIn } from './auth/SignIn';
import { Classes } from './classes/Classes';

export function App({ auth, client }: { auth: Auth; client?: ApiClient }) {
  const api = useMemo(
    () =>
      client ??
      createApiClient(undefined, undefined, () => auth.getAccessToken()),
    [auth, client],
  );

  return (
    <Box component="main" sx={{ px: 3, pb: 3 }}>
      <CssBaseline />
      <h1>Umfrageauswertung</h1>
      <SignIn auth={auth}>
        {(account) => (
          <BrowserRouter>
            <Classes client={api} username={account.username} />
          </BrowserRouter>
        )}
      </SignIn>
    </Box>
  );
}
