import { useEffect, useState } from 'react';
import { createApiClient, type ApiClient } from './api/client';

type GreetingState =
  | { status: 'loading' }
  | { status: 'loaded'; message: string }
  | { status: 'error' };

const defaultClient = createApiClient();

export function App({ client = defaultClient }: { client?: ApiClient }) {
  const [greeting, setGreeting] = useState<GreetingState>({
    status: 'loading',
  });

  useEffect(() => {
    let active = true;
    const load = async () => {
      try {
        const { data } = await client.GET('/hello');
        if (active) {
          setGreeting(
            data
              ? { status: 'loaded', message: data.message }
              : { status: 'error' },
          );
        }
      } catch {
        if (active) {
          setGreeting({ status: 'error' });
        }
      }
    };
    void load();
    return () => {
      active = false;
    };
  }, [client]);

  return (
    <main>
      <h1>Umfrageauswertung</h1>
      {greeting.status === 'loading' && <p>Wird geladen …</p>}
      {greeting.status === 'loaded' && <p>{greeting.message}</p>}
      {greeting.status === 'error' && (
        <p role="alert">Die API ist nicht erreichbar.</p>
      )}
    </main>
  );
}
