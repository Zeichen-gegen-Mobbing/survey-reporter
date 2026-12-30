import { fireEvent, render, screen } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import { SignIn } from './SignIn';
import type { Auth, SessionState } from './auth';

function fakeAuth(state: SessionState): Auth {
  return {
    start: vi.fn(() => Promise.resolve(state)),
    signIn: vi.fn(() => Promise.resolve()),
    signOut: vi.fn(() => Promise.resolve()),
    getAccessToken: vi.fn(() => Promise.resolve('[ACCESS_TOKEN]')),
  };
}

const content = () => <p>Inhalt</p>;

describe('SignIn', () => {
  it('forwards to the sign-in page without a click', async () => {
    const auth = fakeAuth({ status: 'signedOut' });
    render(<SignIn auth={auth}>{content}</SignIn>);

    expect(
      await screen.findByText('Du wirst zur Anmeldung weitergeleitet …'),
    ).toBeInTheDocument();
    expect(auth.signIn).toHaveBeenCalledOnce();
    expect(screen.queryByText('Inhalt')).not.toBeInTheDocument();
  });

  it('shows an error if forwarding fails and tries again on request', async () => {
    const auth = fakeAuth({ status: 'signedOut' });
    vi.mocked(auth.signIn).mockRejectedValueOnce(new Error('offline'));
    render(<SignIn auth={auth}>{content}</SignIn>);

    fireEvent.click(
      await screen.findByRole('button', { name: 'Erneut anmelden' }),
    );

    expect(auth.signIn).toHaveBeenCalledTimes(2);
    expect(
      screen.getByText('Du wirst zur Anmeldung weitergeleitet …'),
    ).toBeInTheDocument();
  });

  it('signs in again after a logout only on request', async () => {
    const auth = fakeAuth({ status: 'loggedOut' });
    render(<SignIn auth={auth}>{content}</SignIn>);

    expect(
      await screen.findByRole('heading', { name: 'Du bist abgemeldet' }),
    ).toBeInTheDocument();
    expect(auth.signIn).not.toHaveBeenCalled();
    fireEvent.click(screen.getByRole('button', { name: 'Anmelden' }));
    expect(auth.signIn).toHaveBeenCalledOnce();
  });

  it('shows the content to the signed-in user and signs out', async () => {
    const auth = fakeAuth({
      status: 'signedIn',
      account: { name: '[NAME]', username: 'user@example.invalid' },
    });
    render(
      <SignIn auth={auth}>
        {(account) => <p>Inhalt für {account.username}</p>}
      </SignIn>,
    );

    expect(
      await screen.findByText('Angemeldet als [NAME]'),
    ).toBeInTheDocument();
    expect(
      screen.getByText('Inhalt für user@example.invalid'),
    ).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Abmelden' }));
    expect(auth.signOut).toHaveBeenCalled();
  });

  it('explains that the account has no access if sign-in was denied', async () => {
    render(<SignIn auth={fakeAuth({ status: 'denied' })}>{content}</SignIn>);

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Dein Konto ist nicht für die Umfrageauswertung freigeschaltet. Wende dich an die IT, um freigeschaltet zu werden.',
    );
    expect(screen.getByRole('button', { name: 'Abmelden' })).toBeVisible();
    expect(screen.queryByText('Inhalt')).not.toBeInTheDocument();
  });

  it('shows an error if sign-in failed', async () => {
    render(<SignIn auth={fakeAuth({ status: 'error' })}>{content}</SignIn>);

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Die Anmeldung hat nicht geklappt. Versuche es später noch einmal.',
    );
    expect(screen.queryByText('Inhalt')).not.toBeInTheDocument();
  });
});
