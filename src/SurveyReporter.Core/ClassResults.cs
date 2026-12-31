namespace SurveyReporter.Core;

/// <summary>Everything the app shows about one class. The keys come from LamaPoll and can be empty.</summary>
/// <param name="School">The school's key; there is no display name.</param>
/// <param name="Grade">The grade, e.g. <c>7</c>.</param>
/// <param name="Class">The class within the grade, e.g. <c>a</c>.</param>
/// <param name="FinishedResponses">The number of finished responses of the class.</param>
/// <param name="Bullying">For Social Visionaries only, whatever the size of the class (issue #11).</param>
/// <param name="Report">What the teacher may get. The anonymity rules of issue #10 are already applied.</param>
public sealed record ClassResults(
    string School,
    string Grade,
    string Class,
    int FinishedResponses,
    BullyingEvaluation Bullying,
    ClassReport Report);
