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
            },
            { school: 'schule-b', grade: '', class: '', finishedResponses: 1 },
          ],
        })}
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
    render(<Classes client={apiAnswering(200, { classes: [] })} />);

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

    render(<Classes client={client} />);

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
    render(<Classes client={apiAnswering(502, { error })} />);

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
    ['an expired sign-in', apiAnswering(401)],
    [
      'a network error',
      createApiClient('http://localhost/api', () =>
        Promise.reject(new TypeError('Failed to fetch')),
      ),
    ],
  ])('shows a general error for %s', async (_, client) => {
    render(<Classes client={client} />);

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Die Antworten konnten nicht geladen werden. Versuche es später noch einmal.',
    );
  });

  it('keeps loading while redirecting to the sign-in page', async () => {
    const client = createApiClient('http://localhost/api', () =>
      Promise.reject(new RedirectingError()),
    );

    render(<Classes client={client} />);

    await new Promise((resolve) => setTimeout(resolve, 0));
    expect(screen.getByText('Antworten werden geladen …')).toBeInTheDocument();
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });
});
