namespace SurveyReporter.Core;

/// <summary>
/// The number of finished responses of one class. School is the key in LamaPoll; there is no display name.
/// Every key can be empty. The bullying count is <c>null</c> if the survey lacks one of its questions.
/// </summary>
public sealed record ClassResponses(string School, string Grade, string Class, int FinishedResponses, BullyingCount? Bullying);
