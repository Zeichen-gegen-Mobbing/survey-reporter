import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { createApiClient } from './api/client';
import { App } from './App';
import type { Auth, SessionState } from './auth/auth';
import { deniedMessage, signInFailedMessage } from './auth/messages';
import { classResults } from './test/classResults';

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
  beforeEach(() => window.history.replaceState(null, '', '/'));

  it('loads the classes once for all pages', async () => {
    const answer = vi.fn(() =>
      Promise.resolve(Response.json([classResults()])),
    );
    render(
      <App
        auth={signedIn}
        client={createApiClient('http://localhost/api', answer)}
      />,
    );

    fireEvent.click(await screen.findByRole('gridcell', { name: '7A' }));
    fireEvent.click(
      await screen.findByRole('link', { name: 'Bericht erstellen' }),
    );
    fireEvent.click(await screen.findByRole('link', { name: /Zurück/ }));

    expect(
      await screen.findByRole('heading', { name: 'schule-a 7a' }),
    ).toBeVisible();
    expect(answer).toHaveBeenCalledOnce();
  });

  it.each([
    [
      'the browser restores the page',
      () =>
        fireEvent(
          window,
          Object.assign(new Event('pageshow'), { persisted: true }),
        ),
    ],
    [
      'the logout failed',
      () => {
        vi.mocked(signedIn.signOut).mockRejectedValueOnce(new Error('offline'));
        fireEvent.click(screen.getByRole('button', { name: 'Abmelden' }));
      },
    ],
  ])('hides the free text of the report if %s', async (_, leave) => {
    window.history.replaceState(
      null,
      '',
      '/report?school=schule-a&grade=7&class=a',
    );
    const results = classResults({
      report: {
        anonymityLevel: 'Everything',
        hiddenQuestions: 0,
        questions: [
          {
            text: 'Noch etwas?',
            type: 'FreeText',
            answerCount: 12,
            options: [],
            rows: [],
            freeTexts: ['Alles gut.'],
          },
        ],
      },
    });
    render(
      <App
        auth={signedIn}
        client={clientAnswering(Response.json([results]))}
      />,
    );
    fireEvent.change(await screen.findByDisplayValue('Alles gut.'), {
      target: { value: 'Bearbeitet' },
    });

    leave();

    await waitFor(() =>
      expect(screen.queryByDisplayValue('Bearbeitet')).toBeNull(),
    );
    expect(screen.queryByRole('region')).toBeNull();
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
