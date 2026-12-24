namespace SurveyReporter.Core;

/// <summary>
/// The number of finished responses of one class and its bullying count, which is <c>null</c> if it can't be shown
/// (see <see cref="BullyingCount.Of"/>). School is the key in LamaPoll; there is no display name.
/// Every key can be empty.
/// </summary>
public sealed record ClassResponses(string School, string Grade, string Class, int FinishedResponses, BullyingCount? Bullying);
