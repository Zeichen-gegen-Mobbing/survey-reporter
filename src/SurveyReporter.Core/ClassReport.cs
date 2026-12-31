using System.Text.Json.Serialization;

namespace SurveyReporter.Core;

/// <summary>The survey results of one class for its report.</summary>
/// <param name="Content">What the report may contain.</param>
/// <param name="HiddenQuestions">The number of questions left out because too few pupils answered them.</param>
/// <param name="Questions">In the order of the survey.</param>
public sealed record ClassReport(
    ReportContent Content,
    int HiddenQuestions,
    IReadOnlyList<ReportQuestion> Questions);

/// <param name="Text">The question itself.</param>
/// <param name="Type">Tells which of the following lists are filled.</param>
/// <param name="Answers">How many pupils answered. <c>null</c> if the report has only percentages, like all counts.</param>
/// <param name="Options">The answers to a choice question.</param>
/// <param name="Items">The rows of a matrix question.</param>
/// <param name="FreeTexts">The answers to a free-text question, or the texts for "andere:" of a choice question.</param>
public sealed record ReportQuestion(
    string Text,
    ReportQuestionType Type,
    int? Answers,
    IReadOnlyList<ReportOption> Options,
    IReadOnlyList<ReportItem> Items,
    IReadOnlyList<string> FreeTexts);

[JsonConverter(typeof(JsonStringEnumConverter<ReportQuestionType>))]
public enum ReportQuestionType
{
    SingleChoice,
    MultipleChoice,
    Matrix,
    FreeText,
}

/// <param name="Text">The row's text.</param>
/// <param name="Options">Percentages refer to those who answered this row.</param>
public sealed record ReportItem(string Text, IReadOnlyList<ReportOption> Options);

/// <param name="Label">The option's text.</param>
/// <param name="Percent">Whole percentage of those who answered.</param>
/// <param name="Count">How many chose it.</param>
public sealed record ReportOption(string Label, int Percent, int? Count);
