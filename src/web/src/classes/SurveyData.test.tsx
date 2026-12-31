import { act, render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { createApiClient, type ApiClient } from '../api/client';
import { RedirectingError } from '../auth/auth';
import type { ClassResults } from './classPath';
import { SurveyData } from './SurveyData';

function classOf(school: string): ClassResults {
  return {
    school,
    grade: '5',
    class: 'a',
    finishedResponses: 1,
    bullying: { situations: 0, participants: [] },
    report: { content: 'None', hiddenQuestions: 0, questions: [] },
  };
}

function pendingRequest() {
  let resolve: (data: ClassResults[]) => void = () => {};
  const response = new Promise<{ data: ClassResults[]; response: Response }>(
    (done) => {
      resolve = (data) => done({ data, response: new Response() });
    },
  );
  return {
    request: () => response,
    answer: (school: string) => act(async () => resolve([classOf(school)])),
  };
}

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

function renderWith(client: ApiClient) {
  const request = () => client.GET('/classes');
  render(
    <SurveyData request={request} username="user@example.invalid">
      {(classes) => <p>{classes.length} Klassen</p>}
    </SurveyData>,
  );
}

describe('SurveyData', () => {
  it('ignores the late answer to an earlier request', async () => {
    const first = pendingRequest();
    const second = pendingRequest();
    const view = (request: typeof first.request) => (
      <SurveyData request={request} username="user@example.invalid">
        {(classes) => <p>{classes[0]?.school}</p>}
      </SurveyData>
    );
    const { rerender } = render(view(first.request));

    rerender(view(second.request));
    await second.answer('second school');
    await first.answer('first school');

    expect(screen.getByText('second school')).toBeInTheDocument();
  });

  it('shows that the responses are loading', () => {
    const client = createApiClient(
      'http://localhost/api',
      () => new Promise(() => {}),
    );

    renderWith(client);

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
    renderWith(apiAnswering(500, { error }));

    expect(await screen.findByRole('alert')).toHaveTextContent(message);
  });

  it.each([
    ['an answer without details', apiAnswering(500)],
    ['an unknown error', apiAnswering(500, { error: 'Other' })],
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
    [
      'a network error',
      createApiClient('http://localhost/api', () =>
        Promise.reject(new TypeError('Failed to fetch')),
      ),
    ],
  ])('shows a general error for %s', async (_, client) => {
    renderWith(client);

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Die Umfrageauswertung ist gerade nicht erreichbar. Versuche es später noch einmal.',
    );
  });

  it('explains that the account has no access (403)', async () => {
    renderWith(apiAnswering(403));

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Dein Konto user@example.invalid ist nicht für die Umfrageauswertung freigeschaltet. Wende dich an die IT, um freigeschaltet zu werden.',
    );
  });

  it('says that sign-in failed if the API rejects the token (401)', async () => {
    renderWith(apiAnswering(401));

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

    renderWith(client);

    await new Promise((resolve) => setTimeout(resolve, 0));
    expect(screen.getByText('Antworten werden geladen …')).toBeInTheDocument();
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });
});
