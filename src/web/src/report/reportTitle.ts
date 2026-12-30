import { orMissing, orMissingClass } from '../classes/classLabel';
import type { SchoolClass } from '../classes/classPath';

export const reportTitle = (schoolClass: SchoolClass) =>
  `Umfrageergebnisse (${orMissing(schoolClass.school)}, ${orMissingClass(schoolClass)})`;

export const fileName = (schoolClass: SchoolClass) =>
  `${reportTitle(schoolClass)}.pdf`;
