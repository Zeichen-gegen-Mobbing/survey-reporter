namespace SurveyReporter.Core.Reports;

/// <summary>The survey results of one class for its report.</summary>
/// <param name="AnonymityLevel">How much the report may tell.</param>
/// <param name="Limits">The same for every class.</param>
/// <param name="HiddenQuestions">The number of questions left out because too few pupils answered them.</param>
/// <param name="Questions">In the order of the survey.</param>
public sealed record ClassReport(
    AnonymityLevel AnonymityLevel,
    ReportLimits Limits,
    int HiddenQuestions,
    IReadOnlyList<ReportQuestion> Questions);
