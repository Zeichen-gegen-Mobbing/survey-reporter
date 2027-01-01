import Box from '@mui/material/Box';
import Button from '@mui/material/Button';
import { useEffect, useRef } from 'react';
import { Link, useLocation } from 'react-router';
import { orMissing, orMissingClass } from '../classes/classLabel';
import { classPath, useClassInQuery } from '../classes/classPath';
import { findClass, type ClassResult } from '../classes/schoolClass';
import { FreeTextReview } from './FreeTextReview';
import { tooFewResponsesText } from './reportTexts';

/** Prepares the report of the class in the URL: review the free text, then download it. */
export function Report({ classes }: { classes: ClassResult[] }) {
  const schoolClass = useClassInQuery();
  const { state } = useLocation();
  const result = findClass(classes, schoolClass);

  const heading = useRef<HTMLHeadingElement>(null);
  useEffect(() => heading.current?.focus(), []);

  return (
    <>
      <Box sx={{ mt: 1 }}>
        <Button component={Link} to={classPath(schoolClass)} state={state}>
          ← Zurück zur Klasse
        </Button>
      </Box>
      <h2 ref={heading} tabIndex={-1}>
        Freitexte prüfen: {orMissing(schoolClass.school)}{' '}
        {orMissingClass(schoolClass)}
      </h2>
      {!result ? (
        <p>Für diese Klasse gibt es keine beendeten Antworten.</p>
      ) : result.report.anonymityLevel === 'NoReport' ? (
        <p>{tooFewResponsesText(result.report.limits)}</p>
      ) : (
        <FreeTextReview key={classPath(schoolClass)} result={result} />
      )}
    </>
  );
}
