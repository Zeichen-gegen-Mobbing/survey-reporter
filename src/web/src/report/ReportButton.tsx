import Box from '@mui/material/Box';
import Button from '@mui/material/Button';
import { useState } from 'react';
import { Link, useLocation, useNavigate } from 'react-router';
import type { ApiClient } from '../api/client';
import type { SchoolClass } from '../classes/classPath';
import { loadSurveyData } from '../classes/loadSurveyData';
import { loadPdfCreation } from './downloadReport';
import { reportPath } from './reportPath';
import type { ClassReport } from './reportTypes';
import { useReportDownload } from './useReportDownload';

const hints: Record<ClassReport['content'], string> = {
  None: 'Erst ab 5 beendeten Antworten gibt es einen Bericht.',
  PercentagesOnly:
    'Der Bericht enthält nur Prozentwerte und keine Freitexte, weil weniger als 10 Antworten beendet sind.',
  Full: 'Vor dem Herunterladen prüfst du die Freitexte.',
};

/** Only for the button; the API decides what the report really contains. */
const expectedContent = (finishedResponses: number) =>
  finishedResponses < 5
    ? 'None'
    : finishedResponses < 10
      ? 'PercentagesOnly'
      : 'Full';

/** Downloads the report, or opens the page to review its free text first. */
export function ReportButton({
  finishedResponses,
  client,
  username,
  schoolClass,
}: {
  finishedResponses: number;
  client: ApiClient;
  username: string;
  schoolClass: SchoolClass;
}) {
  const content = expectedContent(finishedResponses);
  const { state } = useLocation();
  const navigate = useNavigate();
  const { download, isCreating, message } = useReportDownload(schoolClass);
  const [loading, setLoading] = useState<'loading' | { error: string }>();
  const isLoading = loading === 'loading';

  async function loadAndDownload() {
    setLoading('loading');
    void loadPdfCreation().catch(() => undefined);
    const view = await loadSurveyData(
      () => client.GET('/report', { params: { query: schoolClass } }),
      username,
    );
    if (view.status === 'loading') {
      return;
    }
    if (view.status === 'failed') {
      setLoading({ error: view.message });
      return;
    }
    setLoading(undefined);
    // Meanwhile the class can have enough responses for free text, which must be reviewed.
    if (view.data.content === 'PercentagesOnly') {
      await download(view.data);
    } else {
      void navigate(reportPath(schoolClass), { state });
    }
  }

  return (
    <Box sx={{ my: 2 }}>
      {content === 'Full' ? (
        <Button
          variant="contained"
          component={Link}
          to={reportPath(schoolClass)}
          state={state}
        >
          Bericht erstellen
        </Button>
      ) : (
        <Button
          variant="contained"
          disabled={content === 'None' || isLoading || isCreating}
          onClick={() => void loadAndDownload()}
        >
          Bericht herunterladen
        </Button>
      )}
      <Box
        role="status"
        sx={{ mt: 0.75, fontSize: 14, color: 'text.secondary' }}
      >
        {isLoading
          ? 'Antworten werden geladen …'
          : (loading?.error ?? message ?? hints[content])}
      </Box>
    </Box>
  );
}
