import Box from '@mui/material/Box';
import Button from '@mui/material/Button';
import { useCallback, useEffect, useRef } from 'react';
import { Link, useLocation, type Location } from 'react-router';
import type { ApiClient } from '../api/client';
import { AnswersTable } from './AnswersTable';
import { orMissing } from './classLabel';
import { toPathParams, type SchoolClass } from './classPath';
import { SurveyData } from './SurveyData';

/** The answers of one class to the bullying questions. */
export function BullyingEvaluation({
  client,
  username,
  schoolClass,
}: {
  client: ApiClient;
  username: string;
  schoolClass: SchoolClass;
}) {
  const { school, grade, class: name } = schoolClass;
  const { state } = useLocation() as Location<{ tableQuery?: string } | null>;
  const request = useCallback(
    () =>
      client.GET('/schools/{school}/grades/{grade}/classes/{class}/answers', {
        params: { path: toPathParams({ school, grade, class: name }) },
      }),
    [client, school, grade, name],
  );

  const heading = useRef<HTMLHeadingElement>(null);
  useEffect(() => heading.current?.focus(), []);

  return (
    <>
      <Box sx={{ mt: 1 }}>
        <Button
          component={Link}
          to={{ pathname: '/', search: state?.tableQuery }}
          state={{ lastOpened: schoolClass }}
          sx={{ textTransform: 'none' }}
        >
          ← Zurück zur Klassenauswahl
        </Button>
      </Box>
      <h2 ref={heading} tabIndex={-1}>
        Schule: {orMissing(school)}, Klassenstufe: {orMissing(grade)}, Klasse:{' '}
        {orMissing(name)}
      </h2>
      <SurveyData request={request} username={username}>
        {({ finishedResponses, situations, participants }) =>
          finishedResponses === 0 ? (
            <p>Für diese Klasse gibt es keine beendeten Antworten.</p>
          ) : (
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
          )
        }
      </SurveyData>
    </>
  );
}
