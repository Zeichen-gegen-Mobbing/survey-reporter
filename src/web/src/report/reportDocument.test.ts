import { describe, expect, it } from 'vitest';
import { reportDocument } from './reportDocument';
import type { ClassReport, ReportQuestion } from './reportTypes';

const question: ReportQuestion = {
  text: 'An wen?',
  type: 'MultipleChoice',
  answers: 12,
  options: [{ label: 'andere:', percent: 100, count: 12 }],
  items: [],
  freeTexts: ['meine Oma'],
};
const report: ClassReport = {
  finishedResponses: 12,
  content: 'Full',
  hiddenQuestions: 0,
  questions: [question],
};

const textOf = (changes: Partial<ClassReport> = {}) =>
  JSON.stringify(
    reportDocument(
      { ...report, ...changes },
      { school: 'schule-a', grade: '7', class: 'a' },
      ['<svg/>'],
      new Date(2026, 0, 31),
    ).content,
  );

describe('reportDocument', () => {
  it('names the class, the date and the number of responses', () => {
    const text = textOf();

    expect(text).toContain('Umfrageergebnisse (schule-a, 7a)');
    expect(text).toContain('31. Januar 2026');
    expect(text).toContain('12 beendete Antworten');
  });

  it('shows how many answered and the texts next to the chart', () => {
    const text = textOf();

    expect(text).toContain('Mehrfachauswahl möglich · n = 12');
    expect(text).toContain('meine Oma');
  });

  it('uses the font that has the letters', () => {
    const text = textOf({
      questions: [{ ...question, freeTexts: ['Ayşe'] }],
    });

    expect(text).toContain(
      JSON.stringify([
        { text: 'Ay', font: 'RedHatDisplay' },
        { text: 'ş', font: 'RedHatDisplayExtended' },
        { text: 'e', font: 'RedHatDisplay' },
      ]),
    );
  });

  it('says that only percentages are shown, without the number of answers', () => {
    const text = textOf({
      finishedResponses: 7,
      content: 'PercentagesOnly',
      questions: [{ ...question, answers: null, freeTexts: [] }],
    });

    expect(text).toContain('nur Prozentwerte und keine Freitexte');
    expect(text).not.toContain('n = ');
  });

  it.each([
    [1, 'Eine Frage fehlt'],
    [3, '3 Fragen fehlen'],
  ])('says that %i questions are hidden', (hiddenQuestions, hint) => {
    expect(textOf({ hiddenQuestions })).toContain(hint);
    expect(textOf()).not.toContain('fehl');
  });
});
