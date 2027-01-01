import type { ClassResult } from '../classes/schoolClass';

/** Synthetic result of a class in which nobody meets a criterion. */
export const classResult = (
  changes: Partial<ClassResult> = {},
): ClassResult => ({
  school: 'schule-a',
  grade: '7',
  class: 'a',
  finishedResponses: 12,
  unfinishedResponses: 0,
  bullying: { situations: 0, participants: [] },
  report: { anonymityLevel: 'Everything', hiddenQuestions: 0, questions: [] },
  ...changes,
});
