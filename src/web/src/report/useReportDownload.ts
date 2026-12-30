import { useState } from 'react';
import type { SchoolClass } from '../classes/classPath';
import { downloadReport } from './downloadReport';
import { fileName } from './reportTitle';
import type { ClassReport } from './reportTypes';

/** Downloads the report and tells what happens. */
export function useReportDownload(schoolClass: SchoolClass) {
  const [status, setStatus] = useState<
    'idle' | 'creating' | 'downloaded' | 'failed'
  >('idle');

  async function download(report: ClassReport) {
    setStatus('creating');
    try {
      await downloadReport(report, schoolClass);
      setStatus('downloaded');
    } catch {
      setStatus('failed');
    }
  }

  const messages = {
    idle: undefined,
    creating: 'Bericht wird erstellt …',
    downloaded: `${fileName(schoolClass)} wurde heruntergeladen.`,
    failed:
      'Der Bericht konnte nicht erstellt werden. Lade die Seite neu und versuche es noch einmal.',
  };
  return {
    download,
    isCreating: status === 'creating',
    message: messages[status],
  };
}
