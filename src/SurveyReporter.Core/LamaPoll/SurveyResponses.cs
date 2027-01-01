namespace SurveyReporter.Core.LamaPoll;

/// <param name="Finished">The finished responses, in LamaPoll's order.</param>
/// <param name="Unfinished">Only the class of each unfinished response.</param>
internal sealed record SurveyResponses(IReadOnlyList<SurveyResponse> Finished, IReadOnlyList<SchoolClass> Unfinished);
