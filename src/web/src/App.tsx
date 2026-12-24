import type { ApiClient } from './api/client';
import type { Auth } from './auth/auth';
import { SignIn } from './auth/SignIn';

export function App({ auth, client }: { auth: Auth; client?: ApiClient }) {
  return (
    <main>
      <h1>Umfrageauswertung</h1>
      <SignIn auth={auth} client={client} />
    </main>
  );
}
