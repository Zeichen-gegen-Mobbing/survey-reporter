import pdfMake from 'pdfmake/build/pdfmake';
import { ChoiceChart, MatrixChart } from './charts';
import { pdfFonts } from './pdfFonts';
import { renderSvg } from './renderSvg';
import { chartWidth, reportDocument } from './reportDocument';
import type { ReportedClass } from './reportTypes';

pdfMake.setFonts(pdfFonts);

/** Creates the PDF in the browser, so that edited free text never leaves it. */
export function createReportPdf(results: ReportedClass): Promise<Blob> {
  const { questions } = results.report;
  const withChart = questions.filter(({ type }) => type !== 'FreeText');
  const svgs = renderSvg(
    withChart.map((question) =>
      question.type === 'Matrix' ? (
        <MatrixChart items={question.items} width={chartWidth(question)} />
      ) : (
        <ChoiceChart options={question.options} width={chartWidth(question)} />
      ),
    ),
  );
  const charts = questions.map((question) => svgs[withChart.indexOf(question)]);
  return pdfMake
    .createPdf(reportDocument(results, charts, new Date()))
    .getBlob();
}
