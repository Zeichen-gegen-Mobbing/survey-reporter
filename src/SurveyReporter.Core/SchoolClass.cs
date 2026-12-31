namespace SurveyReporter.Core;

/// <summary>A class of a school. School, grade and class can be empty.</summary>
/// <param name="School">The school's key; there is no display name.</param>
/// <param name="Grade">The grade, e.g. <c>7</c>.</param>
/// <param name="Class">The class within the grade, e.g. <c>a</c>.</param>
/// <param name="Responses">The number of finished responses.</param>
public sealed record SchoolClass(string School, string Grade, string Class, int Responses);
