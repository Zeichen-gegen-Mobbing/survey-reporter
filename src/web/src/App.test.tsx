import { render, screen } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import { createApiClient } from './api/client';
import { App } from './App';
import type { Auth, SessionState } from './auth/auth';
import { deniedMessage, signInFailedMessage } from './auth/messages';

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
  it('shows the classes after sign-in', async () => {
    const classes = [
      { school: 'schule-a', grade: '7', class: 'a', finishedResponses: 12 },
    ];
    render(
      <App auth={signedIn} client={clientAnswering(Response.json(classes))} />,
    );

    expect(
      await screen.findByRole('gridcell', { name: 'schule-a' }),
    ).toBeInTheDocument();
  });

  it('says that sign-in failed if the API rejects the token (401)', async () => {
    render(
      <App
        auth={signedIn}
        client={clientAnswering(new Response(null, { status: 401 }))}
      />,
    );

    expect(await screen.findByRole('alert')).toHaveTextContent(
      signInFailedMessage,
    );
  });

  it('names the account without access and lets it sign out', async () => {
    render(
      <App
        auth={signedIn}
        client={clientAnswering(new Response(null, { status: 403 }))}
      />,
    );

    expect(await screen.findByRole('alert')).toHaveTextContent(deniedMessage);
    expect(screen.getByText('user@example.invalid')).toBeVisible();
    expect(screen.getByRole('button', { name: 'Abmelden' })).toBeVisible();
  });
});
