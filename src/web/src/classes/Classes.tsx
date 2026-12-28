import { useCallback } from 'react';
import type { ApiClient } from '../api/client';
import { BullyingEvaluation } from './BullyingEvaluation';
import { ClassSelection, type ClassResponses } from './ClassSelection';
import { SurveyData } from './SurveyData';
import { useHistoryStep } from './useHistoryStep';

/** All schools and classes with their number of finished responses, and the answers of the opened class. */
export function Classes({
  client,
  username,
}: {
  client: ApiClient;
  username: string;
}) {
  const request = useCallback(() => client.GET('/classes'), [client]);
  const [opened, open, close] = useHistoryStep<{
    row: ClassResponses;
    label: string;
  }>();

  return (
    <SurveyData request={request} username={username}>
      {(classes) =>
        classes.length === 0 ? (
          <p>Es gibt noch keine beendeten Antworten.</p>
        ) : (
          <>
            <ClassSelection
              classes={classes}
              hidden={opened !== undefined}
              onOpen={(row, label) => open({ row, label })}
            />
            {opened && (
              <BullyingEvaluation
                key={JSON.stringify(opened.row)}
                client={client}
                username={username}
                schoolClass={opened.row}
                label={opened.label}
                onBack={close}
              />
            )}
          </>
        )
      }
    </SurveyData>
  );
}
