namespace SurveyReporter.Core.Reports;

/// <param name="Text">The row itself.</param>
/// <param name="Options">Percentages refer to those who answered this row.</param>
public sealed record ReportRow(string Text, IReadOnlyList<ReportOption> Options);
