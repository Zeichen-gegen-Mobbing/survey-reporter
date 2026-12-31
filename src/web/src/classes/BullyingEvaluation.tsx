import Box from '@mui/material/Box';
import Button from '@mui/material/Button';
import { useEffect, useRef } from 'react';
import { Link, useLocation, type Location } from 'react-router';
import { ReportButton } from '../report/ReportButton';
import { AnswersTable } from './AnswersTable';
import { orMissing, orMissingClass } from './classLabel';
import type { ClassResults, SchoolClass } from './classPath';

/** The answers of one class to the bullying questions. */
export function BullyingEvaluation({
  schoolClass,
  results,
}: {
  schoolClass: SchoolClass;
  /** Missing if the class has no finished responses. */
  results: ClassResults | undefined;
}) {
  const { state } = useLocation() as Location<{ tableQuery?: string } | null>;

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
        {orMissing(schoolClass.school)} {orMissingClass(schoolClass)}
      </h2>
      {results ? (
        <Results results={results} />
      ) : (
        <p>Für diese Klasse gibt es keine beendeten Antworten.</p>
      )}
    </>
  );
}

function Results({ results }: { results: ClassResults }) {
  const {
    finishedResponses,
    bullying: { situations, participants },
  } = results;

  return (
    <>
      <ReportButton results={results} />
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
  );
}
