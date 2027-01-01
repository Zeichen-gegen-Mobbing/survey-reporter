import { useEffect, useState, type ReactNode } from 'react';
import type { components } from './api/schema';
import { RedirectingError } from './auth/auth';
import { deniedMessage, signInFailedMessage } from './auth/messages';
import type { ClassResult } from './classes/schoolClass';

type SurveyProviderProblem = components['schemas']['SurveyProviderProblem'];

type ViewState =
  | { status: 'loading' }
  | { status: 'loaded'; data: ClassResult[] }
  | { status: 'failed'; message: string };

const lamaPollMessages: Record<SurveyProviderProblem['error'], string> = {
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
type SurveyRequest = () => Promise<{
  data?: ClassResult[];
  error?: SurveyProviderProblem;
  response: Response;
}>;

async function load(request: SurveyRequest): Promise<ViewState> {
  try {
    const { data, error, response } = await request();
    if (data) {
      return { status: 'loaded', data };
    }
    if (response.status === 403) {
      return { status: 'failed', message: deniedMessage };
    }
    if (response.status === 401) {
      return { status: 'failed', message: signInFailedMessage };
    }
    // The body isn't always a SurveyProviderProblem, e.g. a gateway answers with an HTML page and openapi-fetch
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

/** Loads survey data and shows its children with it, or why it can't be loaded. */
export function SurveyData({
  request,
  children,
}: {
  /** Must be stable: every new function loads again. */
  request: SurveyRequest;
  children: (classes: ClassResult[]) => ReactNode;
}) {
  const [view, setView] = useState<ViewState>({ status: 'loading' });

  useEffect(() => {
    let active = true;
    void load(request).then((next) => {
      if (active) {
        setView(next);
      }
    });
    return () => {
      active = false;
    };
  }, [request]);

  if (view.status === 'loading') {
    return <p>Antworten werden geladen …</p>;
  }
  if (view.status === 'failed') {
    return <p role="alert">{view.message}</p>;
  }
  return children(view.data);
}
