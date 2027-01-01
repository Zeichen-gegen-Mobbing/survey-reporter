namespace SurveyReporter.Core;

/// <summary>
/// A class of a school. School, grade and class can be empty. Case is ignored when classes are compared, like in the
/// maintainer's manual evaluation.
/// </summary>
/// <param name="School">The school's key; there is no display name.</param>
/// <param name="Grade">The grade, e.g. <c>7</c>.</param>
/// <param name="Class">The class within the grade, e.g. <c>a</c>.</param>
public sealed record SchoolClass(string School, string Grade, string Class)
{
    public bool Equals(SchoolClass? other) =>
        other is not null
        && string.Equals(School, other.School, StringComparison.OrdinalIgnoreCase)
        && string.Equals(Grade, other.Grade, StringComparison.OrdinalIgnoreCase)
        && string.Equals(Class, other.Class, StringComparison.OrdinalIgnoreCase);

    public override int GetHashCode() => HashCode.Combine(
        StringComparer.OrdinalIgnoreCase.GetHashCode(School),
        StringComparer.OrdinalIgnoreCase.GetHashCode(Grade),
        StringComparer.OrdinalIgnoreCase.GetHashCode(Class));
}
