import { fileName } from './reportTitle';
import type { ReportedClass } from './reportTypes';

export async function downloadReport(result: ReportedClass) {
  // pdfmake and the charts are large, so they are loaded only when a report is created.
  const { createReportPdf } = await import('./pdf/createReportPdf');
  const url = URL.createObjectURL(await createReportPdf(result));
  const link = document.createElement('a');
  link.href = url;
  link.download = fileName(result);
  link.click();
  // The browser reads the URL only after the click.
  setTimeout(() => URL.revokeObjectURL(url), 60_000);
}
