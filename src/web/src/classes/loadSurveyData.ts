import type { components } from '../api/schema';
import { RedirectingError } from '../auth/auth';
import { deniedMessage, signInFailedMessage } from '../auth/messages';

type LamaPollProblem = components['schemas']['LamaPollProblem'];

export type ViewState<T> =
  | { status: 'loading' }
  | { status: 'loaded'; data: T }
  | { status: 'failed'; message: string };

const lamaPollMessages: Record<LamaPollProblem['error'], string> = {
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

/** An API call with openapi-fetch. */
export type SurveyRequest<T> = () => Promise<{
  data?: T;
  error?: LamaPollProblem;
  response: Response;
}>;

export async function loadSurveyData<T>(
  request: SurveyRequest<T>,
  username: string,
): Promise<ViewState<T>> {
  try {
    const { data, error, response } = await request();
    if (data) {
      return { status: 'loaded', data };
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
