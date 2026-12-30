import Box from '@mui/material/Box';
import Button from '@mui/material/Button';
import { useCallback, useEffect, useRef } from 'react';
import { Link, useLocation, type Location } from 'react-router';
import type { ApiClient } from '../api/client';
import { ReportButton } from '../report/ReportButton';
import { AnswersTable } from './AnswersTable';
import { orMissing, orMissingClass } from './classLabel';
import type { SchoolClass } from './classPath';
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
      client.GET('/bullying-evaluation', {
        params: { query: { school, grade, class: name } },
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
        {orMissing(school)} {orMissingClass(schoolClass)}
      </h2>
      <SurveyData request={request} username={username}>
        {({ finishedResponses, situations, participants }) =>
          finishedResponses === 0 ? (
            <p>Für diese Klasse gibt es keine beendeten Antworten.</p>
          ) : (
            <>
              <ReportButton
                finishedResponses={finishedResponses}
                client={client}
                username={username}
                schoolClass={schoolClass}
              />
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
