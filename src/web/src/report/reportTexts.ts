import type { ReportedClass } from './reportTypes';

type Limits = ReportedClass['report']['limits'];

export const tooFewResponsesText = ({ responsesForReport }: Limits) =>
  `Erst ab ${responsesForReport} beendeten Antworten gibt es einen Bericht.`;

export const percentagesOnlyText = ({ responsesForEverything }: Limits) =>
  `Der Bericht enthält nur Prozentwerte und keine Freitexte, weil weniger als ${responsesForEverything} Antworten beendet sind.`;
