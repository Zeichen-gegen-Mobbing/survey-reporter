import { useEffect, useState } from 'react';
import type { ApiClient } from '../api/client';
import type { components } from '../api/schema';
import { RedirectingError } from '../auth/auth';
import { deniedMessage, signInFailedMessage } from '../auth/messages';

type ClassResponses = components['schemas']['ClassList']['classes'][number];
type LamaPollError = components['schemas']['LamaPollProblem']['error'];

type ViewState =
  | { status: 'loading' }
  | { status: 'loaded'; classes: ClassResponses[] }
  | { status: 'failed'; message: string };

const lamaPollMessages: Record<LamaPollError, string> = {
  Unavailable:
    'LamaPoll ist gerade nicht erreichbar. Versuche es später noch einmal.',
  AccessDenied:
    'LamaPoll verweigert der Umfrageauswertung den Zugriff. Wende dich an die IT.',
  SurveyNotFound:
    'Die Umfrage wurde in LamaPoll nicht gefunden. Wende dich an die IT.',
  SurveyNotUnique:
    'In LamaPoll gibt es mehrere Umfragen mit dem gesuchten Namen. Wende dich an die IT.',
  UnexpectedData:
    'Die Antworten aus LamaPoll haben ein unerwartetes Format. Wende dich an die IT.',
};
const generalMessage =
  'Die Umfrageauswertung ist gerade nicht erreichbar. Versuche es später noch einmal.';

async function loadClasses(
  client: ApiClient,
  username: string,
): Promise<ViewState> {
  try {
    const { data, error, response } = await client.GET('/classes');
    if (data) {
      return { status: 'loaded', classes: data.classes };
    }
    if (response.status === 403) {
      return { status: 'failed', message: deniedMessage(username) };
    }
    if (response.status === 401) {
      return { status: 'failed', message: signInFailedMessage };
    }
    // The body isn't always a LamaPollProblem, e.g. a gateway answers with an HTML page and openapi-fetch
    // then returns its text.
    const reason = error?.error;
    return {
      status: 'failed',
      message: (reason && lamaPollMessages[reason]) || generalMessage,
    };
  } catch (error) {
    // A redirect to the sign-in page is under way: keep loading instead of flashing an error.
    return error instanceof RedirectingError
      ? { status: 'loading' }
      : { status: 'failed', message: generalMessage };
  }
}

/** All schools and classes with their number of finished responses. */
export function Classes({
  client,
  username,
}: {
  client: ApiClient;
  /** Named in the message if the account has no access. */
  username: string;
}) {
  const [view, setView] = useState<ViewState>({ status: 'loading' });

  useEffect(() => {
    let active = true;
    void loadClasses(client, username).then((next) => {
      if (active) {
        setView(next);
      }
    });
    return () => {
      active = false;
    };
  }, [client, username]);

  if (view.status === 'loading') {
    return <p>Antworten werden geladen …</p>;
  }
  if (view.status === 'failed') {
    return <p role="alert">{view.message}</p>;
  }
  if (view.classes.length === 0) {
    return <p>Es gibt noch keine beendeten Antworten.</p>;
  }
  return (
    <table>
      <caption>Beendete Antworten je Klasse</caption>
      <thead>
        <tr>
          <th scope="col">Schule</th>
          <th scope="col">Klassenstufe</th>
          <th scope="col">Klasse</th>
          <th scope="col">Beendete Antworten</th>
        </tr>
      </thead>
      <tbody>
        {view.classes.map((row) => (
          <tr key={JSON.stringify([row.school, row.grade, row.class])}>
            <td>{row.school || 'ohne Angabe'}</td>
            <td>{row.grade || 'ohne Angabe'}</td>
            <td>{row.class || 'ohne Angabe'}</td>
            <td>{row.finishedResponses}</td>
          </tr>
        ))}
      </tbody>
    </table>
  );
}
