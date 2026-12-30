import pdfMake from 'pdfmake/build/pdfmake';
import fonts from 'pdfmake/build/vfs_fonts';
import type { SchoolClass } from '../classes/classPath';
import { ChoiceChart, MatrixChart } from './charts';
import { renderSvg } from './renderSvg';
import { chartWidth, reportDocument } from './reportDocument';
import type { ClassReport } from './reportTypes';

pdfMake.addVirtualFileSystem(fonts);

/** Creates the PDF in the browser, so that edited free text never leaves it. */
export function createReportPdf(
  report: ClassReport,
  schoolClass: SchoolClass,
): Promise<Blob> {
  const withChart = report.questions.filter(({ type }) => type !== 'FreeText');
  const svgs = renderSvg(
    withChart.map((question) =>
      question.type === 'Matrix' ? (
        <MatrixChart items={question.items} width={chartWidth(question)} />
      ) : (
        <ChoiceChart options={question.options} width={chartWidth(question)} />
      ),
    ),
  );
  const charts = report.questions.map(
    (question) => svgs[withChart.indexOf(question)],
  );
  return pdfMake
    .createPdf(reportDocument(report, schoolClass, charts, new Date()))
    .getBlob();
}
