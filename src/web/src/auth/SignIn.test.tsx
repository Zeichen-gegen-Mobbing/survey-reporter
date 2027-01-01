import {
  fireEvent,
  render,
  screen,
  waitFor,
  within,
} from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { SignIn } from './SignIn';
import type { Auth, SessionState } from './auth';
import { deniedMessage, signInFailedMessage } from './messages';

function fakeAuth(state: SessionState): Auth {
  return {
    start: vi.fn(() => Promise.resolve(state)),
    signIn: vi.fn(() => Promise.resolve()),
    signOut: vi.fn(() => Promise.resolve()),
    getAccessToken: vi.fn(() => Promise.resolve('[ACCESS_TOKEN]')),
  };
}

const content = <p>Inhalt</p>;

describe('SignIn', () => {
  afterEach(() => vi.unstubAllEnvs());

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

  it('shows the content and who is signed in, and logs out', async () => {
    const auth = fakeAuth({
      status: 'signedIn',
      account: { name: '[NAME]', username: 'user@example.invalid' },
    });
    render(<SignIn auth={auth}>{content}</SignIn>);

    expect(await screen.findByText('Inhalt')).toBeInTheDocument();
    const header = within(screen.getByRole('banner'));
    expect(header.getByText('[NAME]')).toBeInTheDocument();
    expect(header.getByText('user@example.invalid')).toBeInTheDocument();
    fireEvent.click(header.getByRole('button', { name: 'Abmelden' }));
    expect(auth.signOut).toHaveBeenCalled();
  });

  it('hides the content after a failed logout and tries again', async () => {
    const auth = fakeAuth({
      status: 'signedIn',
      account: { name: '[NAME]', username: 'user@example.invalid' },
    });
    vi.mocked(auth.signOut).mockRejectedValueOnce(new Error('offline'));
    render(<SignIn auth={auth}>{content}</SignIn>);

    fireEvent.click(await screen.findByRole('button', { name: 'Abmelden' }));

    expect(
      await screen.findByRole('heading', { name: 'Abmeldung fehlgeschlagen' }),
    ).toBeInTheDocument();
    expect(screen.queryByText('Inhalt')).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Erneut abmelden' }));
    expect(auth.signOut).toHaveBeenCalledTimes(2);
  });

  it('hides the content if the browser restores the page', async () => {
    const auth = fakeAuth({
      status: 'signedIn',
      account: { name: '[NAME]', username: 'user@example.invalid' },
    });
    render(<SignIn auth={auth}>{content}</SignIn>);
    await screen.findByText('Inhalt');

    fireEvent(
      window,
      Object.assign(new Event('pageshow'), { persisted: true }),
    );

    expect(screen.queryByText('Inhalt')).not.toBeInTheDocument();
  });

  it('shows an account without a display name only once', async () => {
    const username = 'user@example.invalid';
    const auth = fakeAuth({
      status: 'signedIn',
      account: { name: username, username },
    });
    render(<SignIn auth={auth}>{content}</SignIn>);

    expect(await screen.findAllByText(username)).toHaveLength(1);
  });

  it('says that the logout also covers Microsoft', async () => {
    render(<SignIn auth={fakeAuth({ status: 'denied' })}>{content}</SignIn>);

    fireEvent.mouseOver(
      await screen.findByRole('button', { name: 'Abmelden' }),
    );

    expect(await screen.findByRole('tooltip')).toHaveTextContent('Microsoft');
    expect(
      screen.getByRole('button', { name: 'Abmelden' }),
    ).toHaveAccessibleDescription(/Microsoft/);
  });

  it.each<SessionState>([
    { status: 'signedOut' },
    { status: 'loggedOut' },
    { status: 'denied' },
    { status: 'error' },
    { status: 'logoutFailed' },
    { status: 'signedIn', account: { name: '[NAME]', username: '[NAME]' } },
  ])('has the same top bar and footer links when $status', async (state) => {
    vi.stubEnv('VITE_IMPRESSUM_URL', 'https://example.invalid/impressum/');
    render(<SignIn auth={fakeAuth(state)}>{content}</SignIn>);

    await waitFor(() =>
      expect(screen.queryByText('Wird geladen …')).not.toBeInTheDocument(),
    );
    expect(
      within(screen.getByRole('banner')).getByRole('heading', {
        name: 'Umfrageauswertung',
      }),
    ).toBeInTheDocument();
    expect(
      within(screen.getByRole('contentinfo')).getByRole('link', {
        name: 'Lizenzen',
      }),
    ).toHaveAttribute('href', '/licenses.txt');
    expect(
      within(screen.getByRole('contentinfo')).getByRole('link', {
        name: 'Impressum',
      }),
    ).toHaveAttribute('href', 'https://example.invalid/impressum/');
  });

  it('explains that the account has no access if sign-in was denied', async () => {
    render(<SignIn auth={fakeAuth({ status: 'denied' })}>{content}</SignIn>);

    expect(await screen.findByRole('alert')).toHaveTextContent(deniedMessage);
    expect(screen.getByRole('button', { name: 'Abmelden' })).toBeVisible();
    expect(screen.queryByText('Inhalt')).not.toBeInTheDocument();
  });

  it('shows an error if sign-in failed', async () => {
    render(<SignIn auth={fakeAuth({ status: 'error' })}>{content}</SignIn>);

    expect(await screen.findByRole('alert')).toHaveTextContent(
      signInFailedMessage,
    );
    expect(screen.queryByText('Inhalt')).not.toBeInTheDocument();
  });
});
