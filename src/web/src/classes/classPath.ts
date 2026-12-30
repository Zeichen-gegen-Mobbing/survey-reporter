import { useMatch, useSearchParams } from 'react-router';
import type { components } from '../api/schema';

export type SchoolClass = Pick<
  components['schemas']['ClassResponses'],
  'school' | 'grade' | 'class'
>;

const pathname = '/class';

/** The URL of a class in the app. */
export const classPath = ({ school, grade, class: name }: SchoolClass) =>
  `${pathname}?${new URLSearchParams({ school, grade, class: name })}`;

/** The class in the query parameters of the current URL. */
export function useClassInQuery(): SchoolClass {
  const [query] = useSearchParams();
  return {
    school: query.get('school') ?? '',
    grade: query.get('grade') ?? '',
    class: query.get('class') ?? '',
  };
}

/** The class in the current URL. */
export function useLinkedClass(): SchoolClass | undefined {
  const isClassPage = useMatch(pathname);
  const schoolClass = useClassInQuery();
  return isClassPage ? schoolClass : undefined;
}

/** Ignores case, like the API. */
export const isSameClass = (a: SchoolClass, b: SchoolClass) =>
  (['school', 'grade', 'class'] as const).every(
    (key) => a[key].toLowerCase() === b[key].toLowerCase(),
  );
