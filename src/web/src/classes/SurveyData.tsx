import { useEffect, useState, type ReactNode } from 'react';
import {
  loadSurveyData,
  type SurveyRequest,
  type ViewState,
} from './loadSurveyData';

/** Loads survey data and shows its children with it, or why it can't be loaded. */
export function SurveyData<T>({
  request,
  username,
  children,
}: {
  /** Must be stable: every new function loads again. */
  request: SurveyRequest<T>;
  /** Named in the message if the account has no access. */
  username: string;
  children: (data: T) => ReactNode;
}) {
  const [view, setView] = useState<ViewState<T>>({ status: 'loading' });

  useEffect(() => {
    let active = true;
    void loadSurveyData(request, username).then((next) => {
      if (active) {
        setView(next);
      }
    });
    return () => {
      active = false;
    };
  }, [request, username]);

  if (view.status === 'loading') {
    return <p>Antworten werden geladen …</p>;
  }
  if (view.status === 'failed') {
    return <p role="alert">{view.message}</p>;
  }
  return children(view.data);
}
