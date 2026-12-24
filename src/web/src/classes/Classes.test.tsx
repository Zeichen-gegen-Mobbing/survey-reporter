import { render, screen, within } from '@testing-library/react';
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
  it('shows the finished responses per school and class', async () => {
    render(
      <Classes
        client={apiAnswering(200, {
          classes: [
            {
              school: 'schule-a',
              grade: '7',
              class: 'a',
              finishedResponses: 12,
              bullying: null,
            },
            {
              school: 'schule-b',
              grade: '',
              class: '',
              finishedResponses: 1,
              bullying: null,
            },
          ],
          missingBullyingVariables: [],
          minimumBullyingResponses: 5,
        })}
        username="user@example.invalid"
      />,
    );

    const table = await screen.findByRole('table', {
      name: 'Beendete Antworten je Klasse',
    });
    const cells = within(table)
      .getAllByRole('row')
      .map((row) => Array.from(row.children, (cell) => cell.textContent));
    expect(cells).toEqual([
      ['Schule', 'Klassenstufe', 'Klasse', 'Beendete Antworten'],
      ['schule-a', '7', 'a', '12'],
      ['schule-b', 'ohne Angabe', 'ohne Angabe', '1'],
    ]);
  });

  it('says that there are no finished responses yet', async () => {
    render(
      <Classes
        client={apiAnswering(200, {
          classes: [],
          missingBullyingVariables: [],
          minimumBullyingResponses: 5,
        })}
        username="user@example.invalid"
      />,
    );

    expect(
      await screen.findByText('Es gibt noch keine beendeten Antworten.'),
    ).toBeInTheDocument();
    expect(screen.queryByRole('table')).not.toBeInTheDocument();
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
      () => Promise.resolve(Response.json({ classes: [] })),
      () => Promise.reject(new RedirectingError()),
    );

    render(<Classes client={client} username="user@example.invalid" />);

    await new Promise((resolve) => setTimeout(resolve, 0));
    expect(screen.getByText('Antworten werden geladen …')).toBeInTheDocument();
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });
});
