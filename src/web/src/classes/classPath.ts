import type { components } from '../api/schema';

export type SchoolClass = Pick<
  components['schemas']['ClassResponses'],
  'school' | 'grade' | 'class'
>;

/** A path segment can't be empty, so _ stands for an empty school, grade or class. */
const toSegment = (key: string) => key || '_';

export const toPathParams = ({ school, grade, class: name }: SchoolClass) => ({
  school: toSegment(school),
  grade: toSegment(grade),
  class: toSegment(name),
});
