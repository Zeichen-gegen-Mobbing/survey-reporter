import { generatePath, useMatch } from 'react-router';
import type { components } from '../api/schema';

export type SchoolClass = Pick<
  components['schemas']['ClassResponses'],
  'school' | 'grade' | 'class'
>;

const pattern = '/schools/:school/grades/:grade/classes/:class';

/** A path segment can't be empty, so _ stands for an empty school, grade or class. */
const toSegment = (key: string) => key || '_';
const fromSegment = (segment = '_') => (segment === '_' ? '' : segment);

export const toPathParams = ({ school, grade, class: name }: SchoolClass) => ({
  school: toSegment(school),
  grade: toSegment(grade),
  class: toSegment(name),
});

/** The URL of a class in the app. */
export const classPath = (schoolClass: SchoolClass) =>
  generatePath(pattern, toPathParams(schoolClass));

/** The class in the current URL. */
export function useLinkedClass(): SchoolClass | undefined {
  const params = useMatch(pattern)?.params;
  return (
    params && {
      school: fromSegment(params.school),
      grade: fromSegment(params.grade),
      class: fromSegment(params.class),
    }
  );
}

/** Ignores case, like the API. */
export const isSameClass = (a: SchoolClass, b: SchoolClass) =>
  (['school', 'grade', 'class'] as const).every(
    (key) => a[key].toLowerCase() === b[key].toLowerCase(),
  );
