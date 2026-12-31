import Box from '@mui/material/Box';
import Button from '@mui/material/Button';
import { Link, useLocation } from 'react-router';
import { reportPath } from './reportPath';
import { percentagesOnlyText, tooFewResponsesText } from './reportTexts';
import type { ReportedClass } from './reportTypes';
import { useReportDownload } from './useReportDownload';

const hints: Record<ReportedClass['report']['anonymityLevel'], string> = {
  NoReport: tooFewResponsesText,
  PercentagesOnly: percentagesOnlyText,
  Everything: 'Vor dem Herunterladen prüfst du die Freitexte.',
};

/** Downloads the report, or opens the page to review its free text first. */
export function ReportButton({ results }: { results: ReportedClass }) {
  const { anonymityLevel } = results.report;
  const { state } = useLocation();
  const { download, isCreating, message } = useReportDownload();

  return (
    <Box sx={{ my: 2 }}>
      {anonymityLevel === 'Everything' ? (
        <Button
          variant="contained"
          component={Link}
          to={reportPath(results)}
          state={state}
        >
          Bericht erstellen
        </Button>
      ) : (
        <Button
          variant="contained"
          disabled={anonymityLevel === 'NoReport' || isCreating}
          onClick={() => void download(results)}
        >
          Bericht herunterladen
        </Button>
      )}
      <Box
        role="status"
        sx={{ mt: 0.75, fontSize: 14, color: 'text.secondary' }}
      >
        {message ?? hints[anonymityLevel]}
      </Box>
    </Box>
  );
}
