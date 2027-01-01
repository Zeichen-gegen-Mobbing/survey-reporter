import type { Content, TDocumentDefinitions } from 'pdfmake/interfaces';
import { inFonts, mainFont } from './fontNames';
import { dark, matrixColor } from './matrixColors';
import { percentagesOnlyText } from '../reportTexts';
import { reportTitle } from '../reportTitle';
import type { ReportedClass, ReportQuestion } from '../reportTypes';

// 16:9 in points, like the reports so far (254 mm x 142.875 mm).
const pageSize = { width: 720, height: 405 };
const margin = 36;
const contentWidth = pageSize.width - 2 * margin;
const textsWidth = 200;
const columnGap = 20;

/** Texts of the pupils next to the chart, e.g. for "andere:", need space. */
export const chartWidth = ({ freeTexts }: ReportQuestion) =>
  freeTexts.length > 0 ? contentWidth - textsWidth - columnGap : contentWidth;

const hints = ({
  anonymityLevel,
  limits,
  hiddenQuestions,
}: ReportedClass['report']) => [
  ...(anonymityLevel === 'PercentagesOnly'
    ? [percentagesOnlyText(limits)]
    : []),
  ...(hiddenQuestions > 0
    ? [
        `${hiddenQuestions === 1 ? 'Eine Frage fehlt' : `${hiddenQuestions} Fragen fehlen`}, weil weniger als ${limits.answersPerQuestion} Personen geantwortet haben.`,
      ]
    : []),
];

function answersNote({ type, answerCount }: ReportQuestion) {
  return [
    ...(type === 'MultipleChoice' ? ['Mehrfachauswahl möglich'] : []),
    ...(type !== 'FreeText' && answerCount !== null
      ? [`n = ${answerCount}`]
      : []),
  ].join(' · ');
}

/** The labels of a legend that fit into one line, roughly. */
const legendLength = 90;

function legend({ rows }: ReportQuestion): Content {
  const labels = (rows[0]?.options ?? []).map(({ label }) => label);
  // Without this, pdfmake sometimes wraps a label although there is space.
  const noWrap = labels.join('').length <= legendLength;
  return {
    columns: labels.map((label, index) => ({
      width: 'auto',
      columns: [
        {
          width: 14,
          canvas: [
            {
              type: 'rect',
              x: 0,
              y: 2,
              w: 9,
              h: 9,
              color: matrixColor(index).color,
            },
          ],
        },
        { width: 'auto', text: label, noWrap },
      ],
      columnGap: 0,
    })),
    columnGap: 16,
    fontSize: 10,
    margin: [0, 0, 0, 8],
  };
}

function questionContent(question: ReportQuestion, svg: string | undefined) {
  const { type, freeTexts } = question;
  if (!svg) {
    return freeTexts.length > 0
      ? { ul: freeTexts.map(inFonts) }
      : { text: 'Keine Freitexte im Bericht.', color: '#5f5f5f' };
  }
  const chart: Content = { svg, width: chartWidth(question) };
  if (type === 'Matrix') {
    return [legend(question), chart];
  }
  return freeTexts.length > 0
    ? {
        columns: [
          { ...chart, width: chartWidth(question) },
          { width: textsWidth, stack: [{ ul: freeTexts.map(inFonts) }] },
        ],
        columnGap,
      }
    : chart;
}

/** @param charts The SVG of the chart of each question; a free-text question has none. */
export function reportDocument(
  result: ReportedClass,
  charts: (string | undefined)[],
  date: Date,
): TDocumentDefinitions {
  const { finishedResponses, report } = result;
  const title = reportTitle(result);
  return {
    pageSize,
    pageMargins: margin,
    info: { title },
    language: 'de',
    defaultStyle: { font: mainFont, fontSize: 12, color: dark },
    content: [
      { ...inFonts(title), fontSize: 26, bold: true, margin: [0, 90, 0, 8] },
      {
        text: date.toLocaleDateString('de-DE', { dateStyle: 'long' }),
        fontSize: 14,
        margin: [0, 0, 0, 16],
      },
      { text: `${finishedResponses} beendete Antworten`, fontSize: 14 },
      ...hints(report).map((text) => ({
        text,
        margin: [0, 10, 0, 0] as [number, number, number, number],
      })),
      ...report.questions.map((question, index) => ({
        pageBreak: 'before' as const,
        stack: [
          { text: question.text, fontSize: 16, bold: true },
          {
            text: answersNote(question),
            color: '#5f5f5f',
            fontSize: 10,
            margin: [0, 4, 0, 12] as [number, number, number, number],
          },
          questionContent(question, charts[index]),
        ],
      })),
    ],
  };
}
