import type { components } from '../api/schema';

export type ClassReport = components['schemas']['ClassReport'];
export type ReportQuestion = ClassReport['questions'][number];
export type ReportOption = ReportQuestion['options'][number];
