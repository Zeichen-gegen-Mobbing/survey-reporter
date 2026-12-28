import Box from '@mui/material/Box';
import Button from '@mui/material/Button';
import { useCallback, useEffect, useRef } from 'react';
import type { ApiClient } from '../api/client';
import type { components } from '../api/schema';
import { AnswersTable } from './AnswersTable';
import { SurveyData } from './SurveyData';

type SchoolClass = components['schemas']['SchoolClass'];

/** The answers of one class to the bullying questions. */
export function BullyingEvaluation({
  client,
  username,
  schoolClass: { school, grade, class: name },
  label,
  onBack,
}: {
  client: ApiClient;
  username: string;
  schoolClass: SchoolClass;
  label: string;
  onBack: () => void;
}) {
  const request = useCallback(
    () =>
      client.POST('/classes/answers', { body: { school, grade, class: name } }),
    [client, school, grade, name],
  );

  const heading = useRef<HTMLHeadingElement>(null);
  useEffect(() => heading.current?.focus(), []);

  return (
    <>
      <Box sx={{ mt: 1 }}>
        <Button onClick={onBack} sx={{ textTransform: 'none' }}>
          ← Zurück zur Klassenauswahl
        </Button>
      </Box>
      <h2 ref={heading} tabIndex={-1}>
        {label}
      </h2>
      <SurveyData request={request} username={username}>
        {({ finishedResponses, situations, participants }) => (
          <>
            <p>
              <strong>
                {situations} von {finishedResponses}
              </strong>{' '}
              {situations === 1 ? 'erfüllt' : 'erfüllen'} alle fünf Kriterien
            </p>
            {participants.length > 0 ? (
              <AnswersTable participants={participants} />
            ) : (
              <p>In dieser Klasse erfüllt niemand eines der Kriterien.</p>
            )}
          </>
        )}
      </SurveyData>
    </>
  );
}
