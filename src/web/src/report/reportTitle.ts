import { orMissing, orMissingClass } from '../classes/classLabel';
import type { SchoolClass } from '../classes/schoolClass';

export const reportTitle = (schoolClass: SchoolClass) =>
  `Umfrageergebnisse (${orMissing(schoolClass.school)}, ${orMissingClass(schoolClass)})`;

export const fileName = (schoolClass: SchoolClass) =>
  // Browsers replace a slash when they save the file.
  `${reportTitle(schoolClass).replaceAll('/', '_')}.pdf`;
