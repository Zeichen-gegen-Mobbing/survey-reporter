namespace SurveyReporter.Core.Reports;

/// <param name="Text">The question itself.</param>
/// <param name="Type">Tells which of the following lists are filled.</param>
/// <param name="AnswerCount">How many pupils answered. <c>null</c> if the report has only percentages, like all counts.</param>
/// <param name="Options">The answers to a choice question.</param>
/// <param name="Rows">The rows of a matrix question.</param>
/// <param name="FreeTexts">The answers to a free-text question, or the texts for "andere:" of a choice question.</param>
public sealed record ReportQuestion(
    string Text,
    ReportQuestionType Type,
    int? AnswerCount,
    IReadOnlyList<ReportOption> Options,
    IReadOnlyList<ReportRow> Rows,
    IReadOnlyList<string> FreeTexts);
