import { render, screen } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import { createApiClient } from './api/client';
import { App } from './App';
import type { Auth, SessionState } from './auth/auth';

const authWith = (state: SessionState): Auth => ({
  start: vi.fn(() => Promise.resolve(state)),
  signIn: vi.fn(() => Promise.resolve()),
  signOut: vi.fn(() => Promise.resolve()),
  getAccessToken: vi.fn(() => Promise.resolve('[ACCESS_TOKEN]')),
});

const signedIn = authWith({
  status: 'signedIn',
  account: { name: '[NAME]', username: 'user@example.invalid' },
});

const clientAnswering = (response: Response) =>
  createApiClient('http://localhost/api', () => Promise.resolve(response));

describe('App', () => {
  it('shows the heading and the sign-in', async () => {
    render(<App auth={authWith({ status: 'signedOut' })} />);

    expect(
      screen.getByRole('heading', { name: 'Umfrageauswertung' }),
    ).toBeInTheDocument();
    expect(
      await screen.findByRole('button', { name: 'Anmelden' }),
    ).toBeInTheDocument();
  });

  it('shows the classes after sign-in', async () => {
    const classes = [
      { school: 'schule-a', grade: '7', class: 'a', finishedResponses: 12 },
    ];
    render(
      <App
        auth={signedIn}
        client={clientAnswering(Response.json({ classes }))}
      />,
    );

    expect(
      await screen.findByRole('cell', { name: 'schule-a' }),
    ).toBeInTheDocument();
  });

  it('names the account without access and lets it sign out', async () => {
    render(
      <App
        auth={signedIn}
        client={clientAnswering(new Response(null, { status: 403 }))}
      />,
    );

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Dein Konto user@example.invalid ist nicht für die Umfrageauswertung freigeschaltet. Wende dich an die IT, um freigeschaltet zu werden.',
    );
    expect(screen.getByRole('button', { name: 'Abmelden' })).toBeVisible();
  });
});
