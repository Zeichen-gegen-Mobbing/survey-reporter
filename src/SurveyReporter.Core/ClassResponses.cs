namespace SurveyReporter.Core;

/// <param name="SchoolClass">The class.</param>
/// <param name="Finished">The number of finished responses.</param>
/// <param name="Unfinished">The number of unfinished responses.</param>
public sealed record ClassResponses(SchoolClass SchoolClass, int Finished, int Unfinished);
