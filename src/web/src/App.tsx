import type { ApiClient } from './api/client';
import type { Auth } from './auth/auth';
import { SignIn } from './auth/SignIn';

export function App({
  auth,
  client,
}: {
  auth: Auth | null;
  client?: ApiClient;
}) {
  return (
    <main>
      <h1>Umfrageauswertung</h1>
      {auth ? (
        <SignIn auth={auth} client={client} />
      ) : (
        <p role="alert">Die Anmeldung ist nicht eingerichtet.</p>
      )}
    </main>
  );
}
