namespace SurveyReporter.Core;

/// <param name="SchoolClass">The class.</param>
/// <param name="Responses">The number of finished responses.</param>
public sealed record ClassResponses(SchoolClass SchoolClass, int Responses);
