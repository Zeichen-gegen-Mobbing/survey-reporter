import { fireEvent, render, screen } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import { SignIn } from './SignIn';
import { createApiClient } from '../api/client';
import { RedirectingError, type Auth, type SessionState } from './auth';

function fakeAuth(state: SessionState): Auth {
  return {
    start: vi.fn(() => Promise.resolve(state)),
    signIn: vi.fn(() => Promise.resolve()),
    signOut: vi.fn(() => Promise.resolve()),
    getAccessToken: vi.fn(() => Promise.resolve('[ACCESS_TOKEN]')),
  };
}

function apiAnswering(status: number) {
  return createApiClient('http://localhost/api', () =>
    Promise.resolve(new Response(null, { status })),
  );
}

const signedIn: SessionState = {
  status: 'signedIn',
  account: { name: '[NAME]', username: 'user@example.invalid' },
};

describe('SignIn', () => {
  it('asks to sign in with the work account', async () => {
    const auth = fakeAuth({ status: 'signedOut' });
    render(<SignIn auth={auth} />);

    expect(
      await screen.findByText('Bitte melde dich mit deinem Arbeitskonto an.'),
    ).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Anmelden' }));
    expect(auth.signIn).toHaveBeenCalled();
  });

  it('shows the signed-in Social Visionary and signs out', async () => {
    const auth = fakeAuth(signedIn);
    render(<SignIn auth={auth} client={apiAnswering(204)} />);

    expect(
      await screen.findByText('Angemeldet als [NAME]'),
    ).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Abmelden' }));
    expect(auth.signOut).toHaveBeenCalled();
  });

  it('checks the access with the access token', async () => {
    const requests: Request[] = [];
    const auth = fakeAuth(signedIn);
    const client = createApiClient(
      'http://localhost/api',
      (request) => {
        requests.push(request);
        return Promise.resolve(new Response(null, { status: 204 }));
      },
      () => auth.getAccessToken(),
    );

    render(<SignIn auth={auth} client={client} />);

    await screen.findByText('Angemeldet als [NAME]');
    expect(requests[0]?.url).toBe('http://localhost/api/access');
    expect(requests[0]?.headers.get('Authorization')).toBe(
      'Bearer [ACCESS_TOKEN]',
    );
  });

  it('explains that the account has no access if the API forbids it', async () => {
    render(<SignIn auth={fakeAuth(signedIn)} client={apiAnswering(403)} />);

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Dein Konto user@example.invalid ist nicht für die Umfrageauswertung freigeschaltet. Wende dich an die IT, um freigeschaltet zu werden.',
    );
    expect(screen.getByRole('button', { name: 'Abmelden' })).toBeVisible();
  });

  it('explains that the account has no access if sign-in was denied', async () => {
    render(<SignIn auth={fakeAuth({ status: 'denied' })} />);

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Dein Konto ist nicht für die Umfrageauswertung freigeschaltet. Wende dich an die IT, um freigeschaltet zu werden.',
    );
  });

  it('says that sign-in failed if the API rejects the token (401)', async () => {
    render(<SignIn auth={fakeAuth(signedIn)} client={apiAnswering(401)} />);

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Die Anmeldung hat nicht geklappt. Versuche es später noch einmal.',
    );
  });

  it('says that the API is unreachable if it answers 500', async () => {
    render(<SignIn auth={fakeAuth(signedIn)} client={apiAnswering(500)} />);

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Die Umfrageauswertung ist gerade nicht erreichbar. Versuche es später noch einmal.',
    );
  });

  it('shows an error if the API is unreachable', async () => {
    const client = createApiClient('http://localhost/api', () =>
      Promise.reject(new TypeError('Failed to fetch')),
    );

    render(<SignIn auth={fakeAuth(signedIn)} client={client} />);

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Die Umfrageauswertung ist gerade nicht erreichbar. Versuche es später noch einmal.',
    );
  });

  it('keeps loading while redirecting to the sign-in page for a token', async () => {
    const auth = {
      ...fakeAuth(signedIn),
      getAccessToken: vi.fn(() => Promise.reject(new RedirectingError())),
    };
    const client = createApiClient(
      'http://localhost/api',
      () => Promise.resolve(new Response(null, { status: 204 })),
      () => auth.getAccessToken(),
    );

    render(<SignIn auth={auth} client={client} />);

    await vi.waitFor(() => expect(auth.getAccessToken).toHaveBeenCalled());
    await new Promise((resolve) => setTimeout(resolve, 0));
    expect(screen.getByText('Wird geladen …')).toBeInTheDocument();
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });

  it('speaks to the user informally (Du)', async () => {
    render(<SignIn auth={fakeAuth({ status: 'error' })} />);

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Versuche es später noch einmal.',
    );
  });

  it('shows an error if sign-in failed', async () => {
    render(<SignIn auth={fakeAuth({ status: 'error' })} />);

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Die Anmeldung hat nicht geklappt. Versuche es später noch einmal.',
    );
  });
});
