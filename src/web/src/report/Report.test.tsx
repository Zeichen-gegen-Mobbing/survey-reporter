import {
  fireEvent,
  render,
  screen,
  waitFor,
  within,
} from '@testing-library/react';
import { BrowserRouter } from 'react-router';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { ClassResult } from '../classes/schoolClass';
import { classResult, limits } from '../test/classResult';
import { downloadReport } from './downloadReport';
import { Report } from './Report';
import type { ReportQuestion } from './reportTypes';

vi.mock('./downloadReport', () => ({
  downloadReport: vi.fn(() => Promise.resolve()),
}));

const question = (
  text: string,
  type: ReportQuestion['type'],
  freeTexts: string[],
): ReportQuestion => ({
  text,
  type,
  answerCount: 12,
  options: [],
  rows: [],
  freeTexts,
});
const result = classResult({
  report: {
    anonymityLevel: 'Everything',
    limits,
    hiddenQuestions: 0,
    questions: [
      question('Seit wann?', 'SingleChoice', []),
      question('An wen?', 'MultipleChoice', ['meine Oma']),
      question('Noch etwas?', 'FreeText', ['Hallo [NAME]!', 'Alles gut.']),
    ],
  },
});
const withText = (text: string, changes: Partial<ClassResult> = {}) =>
  classResult({
    ...changes,
    report: {
      ...result.report,
      questions: [question('Noch etwas?', 'FreeText', [text])],
    },
  });

function renderReport(...classes: ClassResult[]) {
  window.history.replaceState(
    null,
    '',
    '/report?school=schule-a&grade=7&class=a',
  );
  render(<Report classes={classes.length > 0 ? classes : [result]} />, {
    wrapper: BrowserRouter,
  });
}

const answersTo = (name: string) =>
  within(screen.getByRole('region', { name }));
const answer = (name: string, number: number) =>
  answersTo(name).getByRole<HTMLTextAreaElement>('textbox', {
    name: `Antwort ${number}`,
  });

async function downloadedTexts() {
  fireEvent.click(
    screen.getByRole('button', { name: 'Bericht herunterladen' }),
  );
  await waitFor(() => expect(downloadReport).toHaveBeenCalled());
  return vi
    .mocked(downloadReport)
    .mock.lastCall![0].report.questions.map(({ freeTexts }) => freeTexts);
}

describe('Report', () => {
  beforeEach(() => vi.mocked(downloadReport).mockClear());

  it('lists the free text per question', () => {
    renderReport();

    expect(answer('An wen? – andere', 1)).toHaveValue('meine Oma');
    expect(answer('Noch etwas?', 2)).toHaveValue('Alles gut.');
    expect(screen.queryByRole('region', { name: /Seit wann/ })).toBeNull();
  });

  it('downloads the report with the edited texts', async () => {
    renderReport();

    fireEvent.change(answer('An wen? – andere', 1), {
      target: { value: 'Oma' },
    });
    const text = answer('Noch etwas?', 1);
    text.setSelectionRange(6, 12);
    fireEvent.click(
      answersTo('Noch etwas?').getAllByRole('button', {
        name: /Markierten Text/,
      })[0]!,
    );

    expect(await downloadedTexts()).toEqual([
      [],
      ['Oma'],
      ['Hallo [Name entfernt]!', 'Alles gut.'],
    ]);
  });

  it('replaces the selection in a text with Windows line breaks', async () => {
    renderReport(withText('Hallo\r\nMax Muster!'));

    const text = answer('Noch etwas?', 1);
    const start = text.value.indexOf('Max');
    text.setSelectionRange(start, start + 'Max Muster'.length);
    fireEvent.click(screen.getByRole('button', { name: /Markierten Text/ }));

    expect(await downloadedTexts()).toEqual([['Hallo\n[Name entfernt]!']]);
  });

  it('keeps the space after a selection that includes it', () => {
    renderReport(withText('[NAME] nervt.'));

    const text = answer('Noch etwas?', 1);
    text.setSelectionRange(0, '[NAME] '.length);
    fireEvent.click(screen.getByRole('button', { name: /Markierten Text/ }));

    expect(text).toHaveValue('[Name entfernt] nervt.');
  });

  it('keeps the space before a selection that includes it', () => {
    renderReport(withText('Frag [NAME].'));

    const text = answer('Noch etwas?', 1);
    text.setSelectionRange('Frag'.length, 'Frag [NAME]'.length);
    fireEvent.click(screen.getByRole('button', { name: /Markierten Text/ }));

    expect(text).toHaveValue('Frag [Name entfernt].');
  });

  it('shows and downloads only the texts of the class in the URL', async () => {
    renderReport(result, withText('Text von 7b', { class: 'b' }));

    window.history.pushState(
      null,
      '',
      '/report?school=schule-a&grade=7&class=b',
    );
    fireEvent(window, new PopStateEvent('popstate'));
    await screen.findByDisplayValue('Text von 7b');

    expect(await downloadedTexts()).toEqual([['Text von 7b']]);
  });

  it('leaves out removed and empty answers and restores them', async () => {
    renderReport();

    fireEvent.change(answer('An wen? – andere', 1), { target: { value: ' ' } });
    const leaveOut = () =>
      fireEvent.click(
        answersTo('Noch etwas?').getAllByRole('button', {
          name: 'Antwort weglassen',
        })[0]!,
      );
    leaveOut();
    leaveOut();
    fireEvent.click(
      screen.getAllByRole('button', { name: 'Wiederherstellen' })[1]!,
    );

    expect(await downloadedTexts()).toEqual([[], [], ['Alles gut.']]);
  });

  it('offers no report for too few responses', () => {
    renderReport(
      classResult({
        report: {
          anonymityLevel: 'NoReport',
          limits,
          hiddenQuestions: 0,
          questions: [],
        },
      }),
    );

    expect(screen.getByText(/Erst ab 6 beendeten Antworten/)).toBeVisible();
    expect(
      screen.queryByRole('button', { name: 'Bericht herunterladen' }),
    ).toBeNull();
  });

  it('says if the class in the URL has no finished responses', () => {
    renderReport(classResult({ class: 'b' }));

    expect(
      screen.getByText('Für diese Klasse gibt es keine beendeten Antworten.'),
    ).toBeVisible();
  });
});
