using System.Globalization;

namespace SurveyReporter.Core;

public static class FinishedResponses
{
    /// <summary>The columns a response needs to be counted.</summary>
    public static IReadOnlyList<string> Columns { get; } =
        [ResponseColumns.Finished, ResponseColumns.School, ResponseColumns.Grade, ResponseColumns.Class];

    /// <summary>
    /// Counts the finished responses per school, grade and class, sorted by the same.
    /// Case is ignored, like in the maintainer's manual evaluation.
    /// </summary>
    /// <param name="responses">Column name to value, with at least <see cref="Columns"/>.</param>
    public static IReadOnlyList<ClassResponses> CountByClass(IEnumerable<IReadOnlyDictionary<string, string>> responses) =>
        responses
            .Where(response => response[ResponseColumns.Finished] == "1")
            .Select(response => (
                School: response[ResponseColumns.School],
                Grade: response[ResponseColumns.Grade],
                Class: response[ResponseColumns.Class]))
            .GroupBy(key => (key.School.ToUpperInvariant(), key.Grade.ToUpperInvariant(), key.Class.ToUpperInvariant()))
            .Select(group => new ClassResponses(group.First().School, group.First().Grade, group.First().Class, group.Count()))
            .OrderBy(c => c.School, StringComparer.OrdinalIgnoreCase)
            .ThenBy(c => GradeNumber(c.Grade))
            .ThenBy(c => c.Grade, StringComparer.OrdinalIgnoreCase)
            .ThenBy(c => c.Class, StringComparer.OrdinalIgnoreCase)
            .ToList();

    /// <summary>Sorts grade 9 before 10. Grades that are no number come first.</summary>
    private static int GradeNumber(string grade) =>
        int.TryParse(grade, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : -1;
}
