namespace SurveyReporter.Core.Reports;

/// <summary>The limits of the anonymity rules, for the app's texts.</summary>
/// <param name="ResponsesForReport">Finished responses of a class needed for a report.</param>
/// <param name="ResponsesForEverything">Finished responses needed for counts and free text.</param>
/// <param name="AnswersPerQuestion">Answers needed to show a question that is not free text.</param>
public sealed record ReportLimits(int ResponsesForReport, int ResponsesForEverything, int AnswersPerQuestion);
