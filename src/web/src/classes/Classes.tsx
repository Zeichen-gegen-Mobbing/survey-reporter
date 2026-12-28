import { useCallback } from 'react';
import { useNavigate } from 'react-router';
import type { ApiClient } from '../api/client';
import { BullyingEvaluation } from './BullyingEvaluation';
import { classLabel, orMissing } from './classLabel';
import { classPath, isSameClass, useLinkedClass } from './classPath';
import { ClassSelection } from './ClassSelection';
import { SurveyData } from './SurveyData';

/** All schools and classes with their number of finished responses, and the answers of the class in the URL. */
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

  return (
    <SurveyData request={request} username={username}>
      {(classes) => {
        if (classes.length === 0) {
          return <p>Es gibt noch keine beendeten Antworten.</p>;
        }
        const opened =
          linked && classes.find((row) => isSameClass(row, linked));
        return (
          <>
            {linked && !opened && (
              <p role="alert">
                Für die verlinkte Klasse gibt es keine beendeten Antworten.
                Wähle eine Klasse aus der Tabelle.
              </p>
            )}
            <ClassSelection
              classes={classes}
              opened={opened}
              onOpen={(row) => void navigate(classPath(row))}
            />
            {opened && (
              <BullyingEvaluation
                key={classPath(opened)}
                client={client}
                username={username}
                schoolClass={opened}
                label={`Schule: ${orMissing(opened.school)}, Klasse: ${classLabel(opened, classes)}`}
              />
            )}
          </>
        );
      }}
    </SurveyData>
  );
}
