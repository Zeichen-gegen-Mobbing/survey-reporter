import {
  act,
  fireEvent,
  render,
  screen,
  waitFor,
} from '@testing-library/react';
import { BrowserRouter } from 'react-router';
import { describe, expect, it } from 'vitest';
import { createApiClient, type ApiClient } from '../api/client';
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

const renderClasses = (client: ApiClient) =>
  render(
    <BrowserRouter>
      <Classes client={client} username="user@example.invalid" />
    </BrowserRouter>,
  );

describe('Classes', () => {
  it('shows the classes', async () => {
    renderClasses(
      apiAnswering(200, [
        {
          school: 'schule-a',
          grade: '7',
          class: 'a',
          finishedResponses: 12,
        },
      ]),
    );

    expect(
      await screen.findByRole('gridcell', { name: '7A' }),
    ).toBeInTheDocument();
  });

  it('says that there are no finished responses yet', async () => {
    renderClasses(apiAnswering(200, []));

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

    renderClasses(client);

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
    renderClasses(apiAnswering(502, { error }));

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
    renderClasses(client);

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Die Umfrageauswertung ist gerade nicht erreichbar. Versuche es später noch einmal.',
    );
  });

  it('explains that the account has no access (403)', async () => {
    renderClasses(apiAnswering(403));

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Dein Konto user@example.invalid ist nicht für die Umfrageauswertung freigeschaltet. Wende dich an die IT, um freigeschaltet zu werden.',
    );
  });

  it('says that sign-in failed if the API rejects the token (401)', async () => {
    renderClasses(apiAnswering(401));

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

    renderClasses(client);

    await new Promise((resolve) => setTimeout(resolve, 0));
    expect(screen.getByText('Antworten werden geladen …')).toBeInTheDocument();
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });

  describe('with classes', () => {
    const classes = [
      { school: 'schule-a', grade: '7', class: 'a', finishedResponses: 12 },
      { school: 'Schule Ä', grade: '7/8', class: '', finishedResponses: 3 },
    ];
    const renderAt = (path: string, finishedResponses = 12) => {
      window.history.replaceState(null, '', path);
      const requests: string[] = [];
      const client = createApiClient('http://localhost/api', ({ url }) => {
        requests.push(url);
        return Promise.resolve(
          Response.json(
            url.endsWith('/answers')
              ? { finishedResponses, situations: 0, participants: [] }
              : classes,
          ),
        );
      });
      renderClasses(client);
      return requests;
    };
    const cell = (name: string) => screen.findByRole('gridcell', { name });
    const heading = (name: string) => screen.findByRole('heading', { name });
    const headingOf7A = 'Schule: schule-a, Klassenstufe: 7, Klasse: a';

    it('opens the answers of a class at its own URL', async () => {
      renderAt('/');

      fireEvent.click(await cell('7A'));

      expect(await heading(headingOf7A)).toHaveFocus();
      expect(window.location.pathname).toBe(
        '/schools/schule-a/grades/7/classes/a',
      );
      expect(screen.queryByRole('grid')).toBeNull();
      expect(await screen.findByText('0 von 12')).toBeVisible();
    });

    it('loads only the class of a direct link', async () => {
      const requests = renderAt('/schools/schule-a/grades/7/classes/a');

      expect(await screen.findByText('0 von 12')).toBeVisible();
      expect(requests).toEqual([
        'http://localhost/api/schools/schule-a/grades/7/classes/a/answers',
      ]);
    });

    it('goes back to the class table and the opened class', async () => {
      renderAt('/schools/SCHULE-A/grades/7/classes/A');

      fireEvent.click(
        await screen.findByRole('link', { name: /Zurück zur Klassenauswahl/ }),
      );

      await waitFor(async () => expect(await cell('7A')).toHaveFocus());
      expect(window.location.pathname).toBe('/');
    });

    it.each([
      [
        'the link',
        () =>
          fireEvent.click(
            screen.getByRole('link', { name: /Zurück zur Klassenauswahl/ }),
          ),
      ],
      ['the browser', () => act(() => window.history.back())],
    ])('keeps the search of the class table with %s', async (_, goBack) => {
      renderAt('/?search=7a');
      fireEvent.click(await cell('7A'));
      await heading(headingOf7A);

      goBack();

      expect(await cell('7A')).toBeVisible();
      expect(screen.queryByRole('gridcell', { name: '7/8' })).toBeNull();
      expect(window.location.search).toBe('?search=7a');
    });

    it('opens a linked class with empty and encoded keys', async () => {
      renderAt('/schools/Schule%20%C3%84/grades/7%2F8/classes/_');

      expect(
        await heading(
          'Schule: Schule Ä, Klassenstufe: 7/8, Klasse: ohne Angabe',
        ),
      ).toBeVisible();
    });

    it('says that a class has no finished responses', async () => {
      renderAt('/schools/schule-a/grades/9/classes/z', 0);

      expect(
        await screen.findByText(
          'Für diese Klasse gibt es keine beendeten Antworten.',
        ),
      ).toBeVisible();
      expect(screen.queryByText('0 von 0')).toBeNull();
    });
  });
});
