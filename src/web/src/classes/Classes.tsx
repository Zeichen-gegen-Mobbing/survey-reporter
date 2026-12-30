import { useCallback } from 'react';
import { useLocation, useNavigate, type Location } from 'react-router';
import type { ApiClient } from '../api/client';
import { BullyingEvaluation } from './BullyingEvaluation';
import { classPath, useLinkedClass, type SchoolClass } from './classPath';
import { ClassSelection } from './ClassSelection';
import { SurveyData } from './SurveyData';

/** The answers of the class in the URL, or else all classes. Each page loads only its own data. */
export function Classes({
  client,
  username,
}: {
  client: ApiClient;
  username: string;
}) {
  const request = useCallback(() => client.GET('/classes'), [client]);
  const linked = useLinkedClass();
  const navigate = useNavigate();
  const { search, state } = useLocation() as Location<{
    lastOpened?: SchoolClass;
  } | null>;

  if (linked) {
    return (
      <BullyingEvaluation
        key={classPath(linked)}
        client={client}
        username={username}
        schoolClass={linked}
      />
    );
  }
  return (
    <SurveyData request={request} username={username}>
      {(classes) =>
        classes.length === 0 ? (
          <p>Es gibt noch keine beendeten Antworten.</p>
        ) : (
          <ClassSelection
            classes={classes}
            lastOpened={state?.lastOpened}
            onOpen={(row) =>
              void navigate(classPath(row), { state: { tableQuery: search } })
            }
          />
        )
      }
    </SurveyData>
  );
}
