using System.Globalization;

namespace SurveyReporter.Core;

/// <summary>Evaluates the responses of the configured survey. The only user of <see cref="LamaPollClient"/>.</summary>
public sealed class SurveyService(LamaPollClient lamaPoll)
{
    /// <summary>
    /// Counts the finished responses per school, grade and class, sorted by the same.
    /// Case is ignored, like in the maintainer's manual evaluation.
    /// </summary>
    /// <exception cref="LamaPollException">The responses can't be read.</exception>
    public async Task<IReadOnlyList<ClassResponses>> CountFinishedByClassAsync(CancellationToken cancellationToken = default)
    {
        var responses = await lamaPoll.GetResponsesAsync(cancellationToken).ConfigureAwait(false);
        return responses
            .Where(response => response.IsFinished)
            .GroupBy(response => (response.School.ToUpperInvariant(), response.Grade.ToUpperInvariant(), response.Class.ToUpperInvariant()))
            .Select(group => new ClassResponses(group.First().School, group.First().Grade, group.First().Class, group.Count()))
            .OrderBy(c => c.School, StringComparer.OrdinalIgnoreCase)
            .ThenBy(c => GradeNumber(c.Grade))
            .ThenBy(c => c.Grade, StringComparer.OrdinalIgnoreCase)
            .ThenBy(c => c.Class, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>Checks that LamaPoll answers, accepts the API key and has the configured survey. Reads no responses.</summary>
    /// <exception cref="LamaPollException">LamaPoll can't be used.</exception>
    public Task CheckAsync(CancellationToken cancellationToken = default) => lamaPoll.CheckAsync(cancellationToken);

    /// <summary>Sorts grade 9 before 10. Grades that are no number come first.</summary>
    private static int GradeNumber(string grade) =>
        int.TryParse(grade, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : -1;
}
