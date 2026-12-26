using System.Globalization;

namespace SurveyReporter.Core;

public static class FinishedResponses
{
    /// <summary>The columns a response needs to be counted.</summary>
    public static IReadOnlyList<string> Columns { get; } =
        [ResponseColumns.Finished, ResponseColumns.School, ResponseColumns.Grade, ResponseColumns.Class];

    /// <summary>
    /// Counts the finished responses and bullying situations per school, grade and class, sorted by the same.
    /// Case is ignored, like in the maintainer's manual evaluation.
    /// </summary>
    /// <param name="responses">Column name to value, with at least <see cref="Columns"/>. The bullying count also needs <see cref="BullyingCriteria.Variables"/>.</param>
    public static IReadOnlyList<ClassResponses> CountByClass(IEnumerable<IReadOnlyDictionary<string, string>> responses) =>
        responses
            .Where(response => response[ResponseColumns.Finished] == "1")
            .GroupBy(response => (
                response[ResponseColumns.School].ToUpperInvariant(),
                response[ResponseColumns.Grade].ToUpperInvariant(),
                response[ResponseColumns.Class].ToUpperInvariant()))
            .Select(group => group.ToList())
            .Select(group => new ClassResponses(
                group[0][ResponseColumns.School],
                group[0][ResponseColumns.Grade],
                group[0][ResponseColumns.Class],
                group.Count,
                BullyingCount.Of(group)))
            .OrderBy(c => c.School, StringComparer.OrdinalIgnoreCase)
            .ThenBy(c => GradeNumber(c.Grade))
            .ThenBy(c => c.Grade, StringComparer.OrdinalIgnoreCase)
            .ThenBy(c => c.Class, StringComparer.OrdinalIgnoreCase)
            .ToList();

    /// <summary>Sorts grade 9 before 10. Grades that are no number come first.</summary>
    private static int GradeNumber(string grade) =>
        int.TryParse(grade, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : -1;
}
