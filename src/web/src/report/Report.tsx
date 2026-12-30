import Box from '@mui/material/Box';
import Button from '@mui/material/Button';
import { useCallback, useEffect, useRef } from 'react';
import { Link, useLocation } from 'react-router';
import type { ApiClient } from '../api/client';
import { orMissing, orMissingClass } from '../classes/classLabel';
import { classPath, useClassInQuery } from '../classes/classPath';
import { SurveyData } from '../classes/SurveyData';
import { FreeTextReview } from './FreeTextReview';
import { tooFewResponsesText } from './reportTexts';

/** Prepares the report of the class in the URL: review the free text, then download it. */
export function Report({
  client,
  username,
}: {
  client: ApiClient;
  username: string;
}) {
  const schoolClass = useClassInQuery();
  const { school, grade, class: name } = schoolClass;
  const { state } = useLocation();
  const request = useCallback(
    () =>
      client.GET('/report', {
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
          to={classPath(schoolClass)}
          state={state}
          sx={{ textTransform: 'none' }}
        >
          ← Zurück zur Klasse
        </Button>
      </Box>
      <h2 ref={heading} tabIndex={-1}>
        Freitexte prüfen: {orMissing(school)} {orMissingClass(schoolClass)}
      </h2>
      <SurveyData
        key={classPath(schoolClass)}
        request={request}
        username={username}
      >
        {(report) =>
          report.content === 'None' ? (
            <p>{tooFewResponsesText}</p>
          ) : (
            <FreeTextReview report={report} schoolClass={schoolClass} />
          )
        }
      </SurveyData>
    </>
  );
}
