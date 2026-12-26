using System.Globalization;

namespace SurveyReporter.Core;

public static class FinishedResponses
{
    /// <summary>
    /// Counts the finished responses per school, grade and class, sorted by the same.
    /// Case is ignored, like in the maintainer's manual evaluation.
    /// </summary>
    public static IReadOnlyList<ClassResponses> CountByClass(IEnumerable<SurveyResponse> responses) =>
        responses
            .Where(response => response.IsFinished)
            .GroupBy(response => (response.School.ToUpperInvariant(), response.Grade.ToUpperInvariant(), response.Class.ToUpperInvariant()))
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
