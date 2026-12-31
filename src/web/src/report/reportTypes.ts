import type { ClassResults } from '../classes/classPath';

/** The results without the bullying evaluation, which must not get into the report (issue #11). */
export type ReportedClass = Omit<ClassResults, 'bullying'>;
export type ReportQuestion = ClassResults['report']['questions'][number];
export type ReportOption = ReportQuestion['options'][number];
