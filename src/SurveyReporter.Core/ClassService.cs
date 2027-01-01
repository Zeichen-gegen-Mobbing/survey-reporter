using System.Globalization;

namespace SurveyReporter.Core;

/// <summary>Finds the classes that took part in the survey.</summary>
public sealed class ClassService(SurveyService survey)
{
    /// <summary>The classes with finished or unfinished responses, sorted by school, grade and class.</summary>
    public async Task<IReadOnlyList<ClassResponses>> GetClassesAsync(CancellationToken cancellationToken = default)
    {
        var finished = await survey.GetParticipantsByClassAsync(cancellationToken);
        var unfinished = (await survey.GetUnfinishedAsync(cancellationToken)).ToLookup(schoolClass => schoolClass);
        return
        [
            .. finished.Select(group => group.Key)
                .Union(unfinished.Select(group => group.Key))
                .Select(schoolClass => new ClassResponses(schoolClass, finished[schoolClass].Count(), unfinished[schoolClass].Count()))
                .OrderBy(c => c.SchoolClass.School, StringComparer.OrdinalIgnoreCase)
                .ThenBy(c => GradeNumber(c.SchoolClass.Grade))
                .ThenBy(c => c.SchoolClass.Grade, StringComparer.OrdinalIgnoreCase)
                .ThenBy(c => c.SchoolClass.Class, StringComparer.OrdinalIgnoreCase),
        ];
    }

    /// <summary>Sorts grade 9 before 10. Grades that are no number come first.</summary>
    private static int GradeNumber(string grade) =>
        int.TryParse(grade, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : -1;
}
