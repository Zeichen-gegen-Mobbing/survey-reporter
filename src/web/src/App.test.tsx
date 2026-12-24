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

function recordingClient(accessStatus: number) {
  const urls: string[] = [];
  const client = createApiClient('http://localhost/api', (request) => {
    urls.push(request.url);
    return Promise.resolve(
      request.url.endsWith('/access')
        ? new Response(null, { status: accessStatus })
        : Response.json({
            classes: [
              {
                school: 'schule-a',
                grade: '7',
                class: 'a',
                finishedResponses: 12,
              },
            ],
          }),
    );
  });
  return { client, urls };
}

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
    render(<App auth={signedIn} client={recordingClient(204).client} />);

    expect(
      await screen.findByRole('cell', { name: 'schule-a' }),
    ).toBeInTheDocument();
  });

  it('does not load the classes without access', async () => {
    const { client, urls } = recordingClient(403);
    render(<App auth={signedIn} client={client} />);

    await screen.findByRole('alert');
    expect(urls).toEqual(['http://localhost/api/access']);
  });
});
