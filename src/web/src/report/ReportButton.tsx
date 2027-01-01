import Box from '@mui/material/Box';
import Button from '@mui/material/Button';
import { Link, useLocation } from 'react-router';
import { reportPath } from './reportPath';
import { percentagesOnlyText, tooFewResponsesText } from './reportTexts';
import type { ReportedClass } from './reportTypes';
import { useReportDownload } from './useReportDownload';

function hint({ anonymityLevel, limits }: ReportedClass['report']) {
  switch (anonymityLevel) {
    case 'NoReport':
      return tooFewResponsesText(limits);
    case 'PercentagesOnly':
      return percentagesOnlyText(limits);
    case 'Everything':
      return 'Vor dem Herunterladen prüfst du die Freitexte.';
  }
}

/** Downloads the report, or opens the page to review its free text first. */
export function ReportButton({ result }: { result: ReportedClass }) {
  const { anonymityLevel } = result.report;
  const { state } = useLocation();
  const { download, isCreating, message } = useReportDownload();

  return (
    <Box sx={{ my: 2 }}>
      {anonymityLevel === 'Everything' ? (
        <Button
          variant="contained"
          component={Link}
          to={reportPath(result)}
          state={state}
        >
          Bericht erstellen
        </Button>
      ) : (
        <Button
          variant="contained"
          disabled={anonymityLevel === 'NoReport' || isCreating}
          onClick={() => void download(result)}
        >
          Bericht herunterladen
        </Button>
      )}
      <Box
        role="status"
        sx={{ mt: 0.75, fontSize: 14, color: 'text.secondary' }}
      >
        {message ?? hint(result.report)}
      </Box>
    </Box>
  );
}
