import type { SchoolClass } from '../classes/classPath';
import { fileName } from './reportTitle';
import type { ClassReport } from './reportTypes';

/** pdfmake and the charts are large, so they are loaded only when a report is created. */
export const loadPdfCreation = () => import('./createReportPdf');

export async function downloadReport(
  report: ClassReport,
  schoolClass: SchoolClass,
) {
  const { createReportPdf } = await loadPdfCreation();
  const url = URL.createObjectURL(await createReportPdf(report, schoolClass));
  const link = document.createElement('a');
  link.href = url;
  link.download = fileName(schoolClass);
  link.click();
  // The browser reads the URL only after the click.
  setTimeout(() => URL.revokeObjectURL(url), 60_000);
}
