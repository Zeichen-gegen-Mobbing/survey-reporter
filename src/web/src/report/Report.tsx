import Box from '@mui/material/Box';
import Button from '@mui/material/Button';
import { useEffect, useRef } from 'react';
import { Link, useLocation } from 'react-router';
import { orMissing, orMissingClass } from '../classes/classLabel';
import {
  classPath,
  findClass,
  useClassInQuery,
  type ClassResults,
} from '../classes/classPath';
import { FreeTextReview } from './FreeTextReview';
import { tooFewResponsesText } from './reportTexts';

/** Prepares the report of the class in the URL: review the free text, then download it. */
export function Report({ classes }: { classes: ClassResults[] }) {
  const schoolClass = useClassInQuery();
  const { state } = useLocation();
  const results = findClass(classes, schoolClass);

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
        Freitexte prüfen: {orMissing(schoolClass.school)}{' '}
        {orMissingClass(schoolClass)}
      </h2>
      {results && results.report.content !== 'None' ? (
        <FreeTextReview key={classPath(schoolClass)} results={results} />
      ) : (
        <p>{tooFewResponsesText}</p>
      )}
    </>
  );
}
