import { useState } from 'react';
import { downloadReport } from './downloadReport';
import { fileName } from './reportTitle';
import type { ReportedClass } from './reportTypes';

/** Downloads the report and tells what happens. */
export function useReportDownload() {
  const [message, setMessage] = useState<string>();
  const [isCreating, setIsCreating] = useState(false);

  async function download(results: ReportedClass) {
    setIsCreating(true);
    setMessage('Bericht wird erstellt …');
    try {
      await downloadReport(results);
      setMessage(`${fileName(results)} wurde heruntergeladen.`);
    } catch {
      setMessage(
        'Der Bericht konnte nicht erstellt werden. Versuche es noch einmal. Hilft das nicht, lade die Seite neu. Dabei gehen Änderungen an Freitexten verloren.',
      );
    }
    setIsCreating(false);
  }

  return { download, isCreating, message };
}
