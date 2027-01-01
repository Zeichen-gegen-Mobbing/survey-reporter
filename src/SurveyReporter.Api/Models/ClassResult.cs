using SurveyReporter.Core.Bullying;
using SurveyReporter.Core.Reports;

namespace SurveyReporter.Api.Models;

/// <summary>Everything the app shows about one class. School, grade and class can be empty.</summary>
/// <param name="School">The school's key; there is no display name.</param>
/// <param name="Grade">The grade, e.g. <c>7</c>.</param>
/// <param name="Class">The class within the grade, e.g. <c>a</c>.</param>
/// <param name="FinishedResponses">The number of finished responses of the class.</param>
/// <param name="UnfinishedResponses">The number of unfinished responses of the class.</param>
/// <param name="Bullying">For Social Visionaries only, whatever the size of the class (issue #11).</param>
/// <param name="Report">What the teacher may get. The anonymity rules of issue #10 are already applied.</param>
public sealed record ClassResult(
    string School,
    string Grade,
    string Class,
    int FinishedResponses,
    int UnfinishedResponses,
    BullyingEvaluation Bullying,
    ClassReport Report);
