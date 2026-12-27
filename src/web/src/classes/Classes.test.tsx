import {
  act,
  fireEvent,
  render,
  screen,
  waitFor,
} from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { createApiClient } from '../api/client';
import { RedirectingError } from '../auth/auth';
import { Classes } from './Classes';

function apiAnswering(status: number, body?: unknown) {
  return createApiClient('http://localhost/api', () =>
    Promise.resolve(
      new Response(body === undefined ? null : JSON.stringify(body), {
        status,
        headers: { 'Content-Type': 'application/json' },
      }),
    ),
  );
}

describe('Classes', () => {
  it('shows the classes', async () => {
    render(
      <Classes
        client={apiAnswering(200, [
          {
            school: 'schule-a',
            grade: '7',
            class: 'a',
            finishedResponses: 12,
          },
        ])}
        username="user@example.invalid"
      />,
    );

    expect(
      await screen.findByRole('gridcell', { name: '7A' }),
    ).toBeInTheDocument();
  });

  it('says that there are no finished responses yet', async () => {
    render(
      <Classes
        client={apiAnswering(200, [])}
        username="user@example.invalid"
      />,
    );

    expect(
      await screen.findByText('Es gibt noch keine beendeten Antworten.'),
    ).toBeInTheDocument();
    expect(screen.queryByRole('grid')).not.toBeInTheDocument();
  });

  it('shows that the responses are loading', () => {
    const client = createApiClient(
      'http://localhost/api',
      () => new Promise(() => {}),
    );

    render(<Classes client={client} username="user@example.invalid" />);

    expect(screen.getByText('Antworten werden geladen …')).toBeInTheDocument();
  });

  it.each([
    [
      'Unavailable',
      'LamaPoll ist gerade nicht erreichbar. Versuche es später noch einmal.',
    ],
    [
      'AccessDenied',
      'LamaPoll verweigert der Umfrageauswertung den Zugriff. Wende dich an die IT.',
    ],
    [
      'SurveyNotFound',
      'Die Umfrage wurde in LamaPoll nicht gefunden. Wende dich an die IT.',
    ],
    [
      'SurveyNotUnique',
      'In LamaPoll gibt es mehrere Umfragen mit dem gesuchten Namen. Wende dich an die IT.',
    ],
    [
      'UnexpectedData',
      'Die Antworten aus LamaPoll haben ein unerwartetes Format. Wende dich an die IT.',
    ],
  ])('explains the LamaPoll error %s', async (error, message) => {
    render(
      <Classes
        client={apiAnswering(502, { error })}
        username="user@example.invalid"
      />,
    );

    expect(await screen.findByRole('alert')).toHaveTextContent(message);
  });

  it.each([
    ['an answer without details', apiAnswering(502)],
    ['an unknown error', apiAnswering(502, { error: 'Other' })],
    [
      "a gateway's HTML page",
      createApiClient('http://localhost/api', () =>
        Promise.resolve(
          new Response('<html><body>Bad Gateway</body></html>', {
            status: 502,
            headers: { 'Content-Type': 'text/html' },
          }),
        ),
      ),
    ],
    ['a server error', apiAnswering(500)],
    [
      'a network error',
      createApiClient('http://localhost/api', () =>
        Promise.reject(new TypeError('Failed to fetch')),
      ),
    ],
  ])('shows a general error for %s', async (_, client) => {
    render(<Classes client={client} username="user@example.invalid" />);

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Die Umfrageauswertung ist gerade nicht erreichbar. Versuche es später noch einmal.',
    );
  });

  it('explains that the account has no access (403)', async () => {
    render(
      <Classes client={apiAnswering(403)} username="user@example.invalid" />,
    );

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Dein Konto user@example.invalid ist nicht für die Umfrageauswertung freigeschaltet. Wende dich an die IT, um freigeschaltet zu werden.',
    );
  });

  it('says that sign-in failed if the API rejects the token (401)', async () => {
    render(
      <Classes client={apiAnswering(401)} username="user@example.invalid" />,
    );

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Die Anmeldung hat nicht geklappt. Versuche es später noch einmal.',
    );
  });

  it('keeps loading while redirecting to the sign-in page', async () => {
    const client = createApiClient(
      'http://localhost/api',
      () => Promise.resolve(Response.json([])),
      () => Promise.reject(new RedirectingError()),
    );

    render(<Classes client={client} username="user@example.invalid" />);

    await new Promise((resolve) => setTimeout(resolve, 0));
    expect(screen.getByText('Antworten werden geladen …')).toBeInTheDocument();
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });

  it('opens the answers of a class as a step in the history', async () => {
    const requests: Request[] = [];
    const client = createApiClient('http://localhost/api', (request) => {
      requests.push(request);
      return Promise.resolve(
        Response.json(
          request.method === 'POST'
            ? {
                finishedResponses: 12,
                situations: 0,
                uncheckedCriteria: [],
                participants: [],
              }
            : [
                {
                  school: 'schule-a',
                  grade: '7',
                  class: 'a',
                  finishedResponses: 12,
                },
              ],
        ),
      );
    });
    render(<Classes client={client} username="user@example.invalid" />);
    const url = window.location.href;

    fireEvent.click(await screen.findByRole('gridcell', { name: '7A' }));

    const heading = screen.getByRole('heading', {
      name: 'Schule: schule-a, Klasse: 7A',
    });
    expect(heading).toHaveFocus();
    expect(screen.queryByRole('grid')).toBeNull();
    expect(await screen.findByText('0 von 12')).toBeVisible();
    expect(requests).toHaveLength(2);
    expect(await requests[1]!.json()).toEqual({
      school: 'schule-a',
      grade: '7',
      class: 'a',
    });
    expect(requests[1]!.url).toBe('http://localhost/api/classes/answers');
    expect(window.location.href).toBe(url);
    expect(JSON.stringify(window.history.state)).not.toContain('schule-a');

    fireEvent.click(
      screen.getByRole('button', { name: /Zurück zur Klassenauswahl/ }),
    );

    await waitFor(() => expect(screen.getByRole('grid')).toBeVisible());
    expect(heading).not.toBeInTheDocument();
    await waitFor(() =>
      expect(screen.getByRole('gridcell', { name: '7A' })).toHaveFocus(),
    );
  });

  it('shows the class table for a history step other than the opened class', async () => {
    const client = createApiClient('http://localhost/api', (request) =>
      request.method === 'POST'
        ? new Promise(() => {})
        : Promise.resolve(
            Response.json([
              {
                school: 'schule-a',
                grade: '7',
                class: 'a',
                finishedResponses: 1,
              },
            ]),
          ),
    );
    render(<Classes client={client} username="user@example.invalid" />);
    fireEvent.click(await screen.findByRole('gridcell', { name: '7A' }));
    expect(screen.queryByRole('grid')).toBeNull();

    act(() => {
      window.dispatchEvent(
        new PopStateEvent('popstate', { state: { step: 'other' } }),
      );
    });

    expect(screen.getByRole('grid')).toBeVisible();
  });
});
