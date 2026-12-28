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
        var finished = await GetFinishedResponsesAsync(cancellationToken).ConfigureAwait(false);
        return finished
            .GroupBy(response => (response.School.ToUpperInvariant(), response.Grade.ToUpperInvariant(), response.Class.ToUpperInvariant()))
            .Select(group => new ClassResponses(group.First().School, group.First().Grade, group.First().Class, group.Count()))
            .OrderBy(c => c.School, StringComparer.OrdinalIgnoreCase)
            .ThenBy(c => GradeNumber(c.Grade))
            .ThenBy(c => c.Grade, StringComparer.OrdinalIgnoreCase)
            .ThenBy(c => c.Class, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// The answers to the bullying questions in the finished responses of one class. Case is ignored, like in
    /// <see cref="CountFinishedByClassAsync"/>.
    /// </summary>
    /// <exception cref="LamaPollException">The responses can't be read.</exception>
    public async Task<ClassAnswers> GetAnswersAsync(SchoolClass schoolClass, CancellationToken cancellationToken = default)
    {
        var finished = await GetFinishedResponsesOfClassAsync(schoolClass, cancellationToken).ConfigureAwait(false);

        var criteria = Enum.GetValues<BullyingCriterion>();
        var checkedCriteria = criteria.Where(criterion => finished.All(response => criterion.HasQuestionsIn(response))).ToList();
        var participants = finished
            .Select(BullyingAnswers.Of)
            .Select(answers => new ParticipantAnswers(checkedCriteria.FindAll(criterion => criterion.IsMetBy(answers)), answers))
            .Where(participant => participant.MetCriteria.Count > 0)
            .ToList();

        return new ClassAnswers(
            finished.Count,
            checkedCriteria.Count == criteria.Length
                ? participants.Count(participant => participant.MetCriteria.Count == criteria.Length)
                : null,
            criteria.Except(checkedCriteria).ToList(),
            participants);
    }

    /// <inheritdoc cref="LamaPollClient.CheckAsync"/>
    public Task CheckAsync(CancellationToken cancellationToken = default) => lamaPoll.CheckAsync(cancellationToken);

    private async Task<IEnumerable<SurveyResponse>> GetFinishedResponsesAsync(CancellationToken cancellationToken)
    {
        var responses = await lamaPoll.GetResponsesAsync(cancellationToken).ConfigureAwait(false);
        return responses.Where(response => response.IsFinished);
    }

    private async Task<List<SurveyResponse>> GetFinishedResponsesOfClassAsync(SchoolClass schoolClass, CancellationToken cancellationToken)
    {
        var finished = await GetFinishedResponsesAsync(cancellationToken).ConfigureAwait(false);
        return finished
            .Where(response => response.School.Equals(schoolClass.School, StringComparison.OrdinalIgnoreCase)
                && response.Grade.Equals(schoolClass.Grade, StringComparison.OrdinalIgnoreCase)
                && response.Class.Equals(schoolClass.Class, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    /// <summary>Sorts grade 9 before 10. Grades that are no number come first.</summary>
    private static int GradeNumber(string grade) =>
        int.TryParse(grade, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : -1;
}
