namespace SurveyReporter.Core.Reports;

/// <param name="Label">The option's text.</param>
/// <param name="Percent">Whole percentage of those who answered.</param>
/// <param name="Count">How many chose it.</param>
public sealed record ReportOption(string Label, int Percent, int? Count);
