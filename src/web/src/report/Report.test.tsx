import {
  fireEvent,
  render,
  screen,
  waitFor,
  within,
} from '@testing-library/react';
import { BrowserRouter } from 'react-router';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { createApiClient } from '../api/client';
import { downloadReport } from './downloadReport';
import { Report } from './Report';
import type { ClassReport, ReportQuestion } from './reportTypes';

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
  answers: 12,
  options: [],
  items: [],
  freeTexts,
});
const report: ClassReport = {
  finishedResponses: 12,
  content: 'Full',
  hiddenQuestions: 0,
  questions: [
    question('Seit wann?', 'SingleChoice', []),
    question('An wen?', 'MultipleChoice', ['meine Oma']),
    question('Noch etwas?', 'FreeText', ['Hallo [NAME]!', 'Alles gut.']),
  ],
};

async function renderReport(
  data: ClassReport = report,
  otherClass: ClassReport = data,
) {
  window.history.replaceState(
    null,
    '',
    '/report?school=schule-a&grade=7&class=a',
  );
  render(
    <Report
      client={createApiClient('http://localhost/api', (request) =>
        Promise.resolve(
          Response.json(
            new URL(request.url).searchParams.get('class') === 'b'
              ? otherClass
              : data,
          ),
        ),
      )}
      username="user@example.invalid"
    />,
    { wrapper: BrowserRouter },
  );
  await waitFor(() =>
    expect(screen.queryByText('Antworten werden geladen …')).toBeNull(),
  );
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
    .mock.lastCall![0].questions.map(({ freeTexts }) => freeTexts);
}

describe('Report', () => {
  beforeEach(() => vi.mocked(downloadReport).mockClear());

  it('lists the free text per question', async () => {
    await renderReport();

    expect(answer('An wen? – andere', 1)).toHaveValue('meine Oma');
    expect(answer('Noch etwas?', 2)).toHaveValue('Alles gut.');
    expect(screen.queryByRole('region', { name: /Seit wann/ })).toBeNull();
  });

  it('downloads the report with the edited texts', async () => {
    await renderReport();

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
    await renderReport({
      ...report,
      questions: [
        question('Noch etwas?', 'FreeText', ['Hallo\r\nMax Muster!']),
      ],
    });

    const text = answer('Noch etwas?', 1);
    const start = text.value.indexOf('Max');
    text.setSelectionRange(start, start + 'Max Muster'.length);
    fireEvent.click(screen.getByRole('button', { name: /Markierten Text/ }));

    expect(await downloadedTexts()).toEqual([['Hallo\n[Name entfernt]!']]);
  });

  it('shows and downloads only the texts of the class in the URL', async () => {
    await renderReport(report, {
      ...report,
      questions: [question('Noch etwas?', 'FreeText', ['Text von 7b'])],
    });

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
    await renderReport();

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

  it('offers no report for fewer than 5 responses', async () => {
    await renderReport({ ...report, content: 'None', questions: [] });

    expect(screen.getByText(/Erst ab 5 beendeten Antworten/)).toBeVisible();
    expect(
      screen.queryByRole('button', { name: 'Bericht herunterladen' }),
    ).toBeNull();
  });
});
