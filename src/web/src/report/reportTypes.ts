import type { ClassResult } from '../classes/schoolClass';

/** The result without the bullying evaluation, which must not get into the report (issue #11). */
export type ReportedClass = Omit<ClassResult, 'bullying'>;
export type ReportQuestion = ClassResult['report']['questions'][number];
export type ReportOption = ReportQuestion['options'][number];
