import Box from '@mui/material/Box';
import Button from '@mui/material/Button';
import { Link, useLocation } from 'react-router';
import { reportPath } from './reportPath';
import { percentagesOnlyText, tooFewResponsesText } from './reportTexts';
import type { ReportedClass } from './reportTypes';
import { useReportDownload } from './useReportDownload';

const hints: Record<ReportedClass['report']['content'], string> = {
  None: tooFewResponsesText,
  PercentagesOnly: percentagesOnlyText,
  Full: 'Vor dem Herunterladen prüfst du die Freitexte.',
};

/** Downloads the report, or opens the page to review its free text first. */
export function ReportButton({ results }: { results: ReportedClass }) {
  const { content } = results.report;
  const { state } = useLocation();
  const { download, isCreating, message } = useReportDownload();

  return (
    <Box sx={{ my: 2 }}>
      {content === 'Full' ? (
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
          disabled={content === 'None' || isCreating}
          onClick={() => void download(results)}
        >
          Bericht herunterladen
        </Button>
      )}
      <Box
        role="status"
        sx={{ mt: 0.75, fontSize: 14, color: 'text.secondary' }}
      >
        {message ?? hints[content]}
      </Box>
    </Box>
  );
}
