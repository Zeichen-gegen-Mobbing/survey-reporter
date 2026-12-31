namespace SurveyReporter.Core;

/// <summary>The survey results of one class for its report.</summary>
/// <param name="Content">What the report may contain.</param>
/// <param name="HiddenQuestions">The number of questions left out because too few pupils answered them.</param>
/// <param name="Questions">In the order of the survey.</param>
public sealed record ClassReport(
    ReportContent Content,
    int HiddenQuestions,
    IReadOnlyList<ReportQuestion> Questions);
