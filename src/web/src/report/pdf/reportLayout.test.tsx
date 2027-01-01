import { readFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import pdfMake from 'pdfmake/build/pdfmake';
import { describe, expect, it } from 'vitest';
import { classResult, limits } from '../../test/classResult';
import { MatrixChart } from './charts';
import { extendedFont, mainFont } from './fontNames';
import { renderSvg } from './renderSvg';
import { chartWidth, reportDocument } from './reportDocument';
import type { ReportQuestion } from '../reportTypes';

const require = createRequire(import.meta.url);
const fontFile = (weight: number) =>
  readFileSync(
    require.resolve(
      `@fontsource/red-hat-display/files/red-hat-display-latin-${weight}-normal.woff`,
    ),
  ).toString('base64');

pdfMake.addVirtualFileSystem({
  'normal.woff': fontFile(400),
  'bold.woff': fontFile(700),
});
const font = { normal: 'normal.woff', bold: 'bold.woff' };
pdfMake.setFonts({ [mainFont]: font, [extendedFont]: font });

const question: ReportQuestion = {
  text: 'Wie oft ist dir das in den letzten Monaten in der Schule passiert? '.repeat(
    3,
  ),
  type: 'Matrix',
  answerCount: 12,
  options: [],
  rows: Array.from({ length: 10 }, (_, index) => ({
    text: `Zeile ${index + 1}`,
    options: [
      'nie',
      'ein- oder zweimal',
      'mehrmals im Monat',
      'etwa einmal pro Woche',
      'mehrmals pro Woche',
    ].map((label) => ({ label, percent: 20, count: 2 })),
  })),
  freeTexts: [],
};

describe('report layout', () => {
  it('keeps a matrix with a three-line title on one page', async () => {
    const [svg] = renderSvg([
      <MatrixChart rows={question.rows} width={chartWidth(question)} />,
    ]);

    const pdf = await pdfMake
      .createPdf(
        reportDocument(
          classResult({
            report: {
              anonymityLevel: 'Everything',
              limits,
              hiddenQuestions: 0,
              questions: [question],
            },
          }),
          [svg],
          new Date(2026, 0, 31),
        ),
      )
      .getBuffer();

    // The title page and the page of the question.
    expect(pdf.toString('latin1').match(/\/Type \/Page\b/g)).toHaveLength(2);
  });
});
