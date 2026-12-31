using System.Globalization;

namespace SurveyReporter.Core;

/// <summary>Finds the classes that took part in the survey.</summary>
public sealed class ClassService(SurveyService survey)
{
    /// <summary>
    /// The classes with finished responses, sorted by school, grade and class.
    /// Case is ignored, like in the maintainer's manual evaluation.
    /// </summary>
    public async Task<IReadOnlyList<SchoolClass>> GetClassesAsync(CancellationToken cancellationToken = default) =>
    [
        .. (await survey.GetParticipantsAsync(cancellationToken))
            .GroupBy(participant => (participant.School.ToUpperInvariant(), participant.Grade.ToUpperInvariant(), participant.Class.ToUpperInvariant()))
            .Select(group => new SchoolClass(group.First().School, group.First().Grade, group.First().Class, group.Count()))
            .OrderBy(c => c.School, StringComparer.OrdinalIgnoreCase)
            .ThenBy(c => GradeNumber(c.Grade))
            .ThenBy(c => c.Grade, StringComparer.OrdinalIgnoreCase)
            .ThenBy(c => c.Class, StringComparer.OrdinalIgnoreCase),
    ];

    /// <summary>Sorts grade 9 before 10. Grades that are no number come first.</summary>
    private static int GradeNumber(string grade) =>
        int.TryParse(grade, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : -1;
}
