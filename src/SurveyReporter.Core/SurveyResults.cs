namespace SurveyReporter.Core;

/// <summary>The question catalog, in the order of the survey, and all responses with the answers to these questions.</summary>
public sealed record SurveyResults(IReadOnlyList<Question> Questions, IReadOnlyList<ResponseWithAnswers> Responses);

/// <param name="Response">The columns that the app always needs, e.g. the class.</param>
/// <param name="Answers">The value of every variable in the question catalog, empty without an answer. Never log it (NFR-22).</param>
public sealed record ResponseWithAnswers(SurveyResponse Response, IReadOnlyDictionary<string, string> Answers);
