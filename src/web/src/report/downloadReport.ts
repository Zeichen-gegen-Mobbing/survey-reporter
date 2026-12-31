import { fileName } from './reportTitle';
import type { ReportedClass } from './reportTypes';

export async function downloadReport(results: ReportedClass) {
  // pdfmake and the charts are large, so they are loaded only when a report is created.
  const { createReportPdf } = await import('./createReportPdf');
  const url = URL.createObjectURL(await createReportPdf(results));
  const link = document.createElement('a');
  link.href = url;
  link.download = fileName(results);
  link.click();
  // The browser reads the URL only after the click.
  setTimeout(() => URL.revokeObjectURL(url), 60_000);
}
