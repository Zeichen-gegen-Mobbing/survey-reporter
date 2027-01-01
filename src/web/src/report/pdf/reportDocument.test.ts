import { describe, expect, it } from 'vitest';
import { classResult } from '../../test/classResult';
import { reportDocument } from './reportDocument';
import type { ReportedClass, ReportQuestion } from '../reportTypes';

const question: ReportQuestion = {
  text: 'An wen?',
  type: 'MultipleChoice',
  answerCount: 12,
  options: [{ label: 'andere:', percent: 100, count: 12 }],
  rows: [],
  freeTexts: ['meine Oma'],
};

const textOf = (
  changes: Partial<ReportedClass['report']> = {},
  finishedResponses = 12,
) =>
  JSON.stringify(
    reportDocument(
      classResult({
        finishedResponses,
        report: {
          anonymityLevel: 'Everything',
          hiddenQuestions: 0,
          questions: [question],
          ...changes,
        },
      }),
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

  it.each(['😀', '❤', '❤️', '👍🏽', '👩‍👩‍👧', '🇩🇪', '1️⃣'])(
    'uses the font that has the emoji %s and keeps it whole',
    (emoji) => {
      const text = textOf({
        questions: [{ ...question, freeTexts: [`Ja ${emoji} 1`] }],
      });

      expect(text).toContain(
        JSON.stringify([
          { text: 'Ja ', font: 'RedHatDisplay' },
          { text: emoji, font: 'NotoEmoji' },
          { text: ' 1', font: 'RedHatDisplay' },
        ]),
      );
    },
  );

  it('says that only percentages are shown, without the number of answers', () => {
    const text = textOf(
      {
        anonymityLevel: 'PercentagesOnly',
        questions: [{ ...question, answerCount: null, freeTexts: [] }],
      },
      7,
    );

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
