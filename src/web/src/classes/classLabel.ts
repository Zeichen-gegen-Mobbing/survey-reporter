import type { SchoolClass } from './schoolClass';

export const orMissing = (value: string) => value || 'ohne Angabe';

export const orMissingClass = ({ grade, class: name }: SchoolClass) =>
  grade + name || 'ohne Klassenangabe';

const shortLabel = (row: SchoolClass) =>
  `${row.grade}${row.class}`.toUpperCase() || 'ohne Klassenangabe';

/** Different classes can have the same short label, e.g. grade 1 with class 1A and grade 11 with class A. */
export function classLabel(row: SchoolClass, classes: SchoolClass[]) {
  const label = shortLabel(row);
  const isUnique = !classes.some(
    (other) =>
      other !== row &&
      other.school.toLowerCase() === row.school.toLowerCase() &&
      shortLabel(other) === label,
  );
  return isUnique
    ? label
    : `${label} (Klassenstufe: ${orMissing(row.grade)}, Klasse: ${orMissing(row.class)})`;
}
