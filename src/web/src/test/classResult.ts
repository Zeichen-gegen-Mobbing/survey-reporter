import type { ClassResult } from '../classes/schoolClass';

/** Not the limits of the API, so that a number written into a text is noticed. */
export const limits = {
  responsesForReport: 6,
  responsesForEverything: 11,
  answersPerQuestion: 7,
};

/** Synthetic result of a class in which nobody meets a criterion. */
export const classResult = (
  changes: Partial<ClassResult> = {},
): ClassResult => ({
  school: 'schule-a',
  grade: '7',
  class: 'a',
  finishedResponses: 12,
  bullying: { situations: 0, participants: [] },
  report: {
    anonymityLevel: 'Everything',
    limits,
    hiddenQuestions: 0,
    questions: [],
  },
  ...changes,
});
