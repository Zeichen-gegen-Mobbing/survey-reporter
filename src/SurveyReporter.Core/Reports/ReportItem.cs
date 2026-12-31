namespace SurveyReporter.Core.Reports;

/// <param name="Text">The row's text.</param>
/// <param name="Options">Percentages refer to those who answered this row.</param>
public sealed record ReportItem(string Text, IReadOnlyList<ReportOption> Options);
