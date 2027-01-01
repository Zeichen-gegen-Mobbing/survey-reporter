import type { components } from '../api/schema';

export type ClassResult = components['schemas']['ClassResult'];
export type SchoolClass = Pick<ClassResult, 'school' | 'grade' | 'class'>;

/** `undefined` if the class has no finished responses. */
export const findClass = <T extends SchoolClass>(
  classes: T[],
  schoolClass: SchoolClass,
) => classes.find((other) => isSameClass(other, schoolClass));

/** Ignores case, like the API. */
const isSameClass = (a: SchoolClass, b: SchoolClass) =>
  (['school', 'grade', 'class'] as const).every(
    (key) => a[key].toLowerCase() === b[key].toLowerCase(),
  );
