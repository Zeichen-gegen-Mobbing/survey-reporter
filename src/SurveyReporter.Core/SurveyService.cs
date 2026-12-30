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
        var finished = await GetFinishedResponsesAsync(cancellationToken);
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
    public async Task<BullyingEvaluation> GetBullyingEvaluationAsync(SchoolClass schoolClass, CancellationToken cancellationToken = default)
    {
        var finished = await GetFinishedResponsesOfClassAsync(schoolClass, cancellationToken);

        var criteria = Enum.GetValues<BullyingCriterion>();
        var participants = finished
            .Select(BullyingAnswers.Of)
            .Select(answers => new ParticipantAnswers([.. criteria.Where(criterion => criterion.IsMetBy(answers))], answers))
            .Where(participant => participant.MetCriteria.Count > 0)
            .ToList();

        return new BullyingEvaluation(
            finished.Count,
            participants.Count(participant => participant.MetCriteria.Count == criteria.Length),
            participants);
    }

    /// <summary>The results of the finished responses of one class for its report. Case is ignored, like above.</summary>
    /// <exception cref="LamaPollException">The questions or responses can't be read.</exception>
    public async Task<ClassReport> GetReportAsync(SchoolClass schoolClass, CancellationToken cancellationToken = default)
    {
        var results = await lamaPoll.GetResultsAsync(cancellationToken);
        return ClassReport.Of(
            results.Questions,
            [.. results.Responses
                .Where(item => item.Response.IsFinished && item.Response.IsFrom(schoolClass))
                .Select(item => item.Answers)]);
    }

    /// <inheritdoc cref="LamaPollClient.CheckAsync"/>
    public Task CheckAsync(CancellationToken cancellationToken = default) => lamaPoll.CheckAsync(cancellationToken);

    private async Task<IEnumerable<SurveyResponse>> GetFinishedResponsesAsync(CancellationToken cancellationToken)
    {
        var results = await lamaPoll.GetResultsAsync(cancellationToken);
        return results.Responses.Select(item => item.Response).Where(response => response.IsFinished);
    }

    private async Task<List<SurveyResponse>> GetFinishedResponsesOfClassAsync(SchoolClass schoolClass, CancellationToken cancellationToken)
    {
        var finished = await GetFinishedResponsesAsync(cancellationToken);
        return finished.Where(response => response.IsFrom(schoolClass)).ToList();
    }

    /// <summary>Sorts grade 9 before 10. Grades that are no number come first.</summary>
    private static int GradeNumber(string grade) =>
        int.TryParse(grade, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : -1;
}
