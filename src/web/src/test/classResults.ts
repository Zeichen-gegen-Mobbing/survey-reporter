import type { ClassResults } from '../classes/classPath';

/** Synthetic results of a class in which nobody meets a criterion. */
export const classResults = (
  changes: Partial<ClassResults> = {},
): ClassResults => ({
  school: 'schule-a',
  grade: '7',
  class: 'a',
  finishedResponses: 12,
  bullying: { situations: 0, participants: [] },
  report: { anonymityLevel: 'Everything', hiddenQuestions: 0, questions: [] },
  ...changes,
});
