import { useMemo } from 'react';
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
    <main>
      <h1>Umfrageauswertung</h1>
      <SignIn auth={auth}>
        {(account) => <Classes client={api} username={account.username} />}
      </SignIn>
    </main>
  );
}
