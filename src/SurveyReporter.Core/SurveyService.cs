using System.Globalization;

namespace SurveyReporter.Core;

/// <summary>Evaluates the responses of the configured survey. The only user of <see cref="LamaPollClient"/>.</summary>
public sealed class SurveyService(LamaPollClient lamaPoll)
{
    /// <summary>
    /// The results per school, grade and class with finished responses, sorted by the same.
    /// Case is ignored, like in the maintainer's manual evaluation.
    /// </summary>
    /// <exception cref="LamaPollException">The questions or responses can't be read.</exception>
    public async Task<IReadOnlyList<ClassResults>> GetClassesAsync(CancellationToken cancellationToken = default)
    {
        var results = await lamaPoll.GetResultsAsync(cancellationToken);
        return results.Responses
            .Where(item => item.Response.IsFinished)
            .GroupBy(item => (item.Response.School.ToUpperInvariant(), item.Response.Grade.ToUpperInvariant(), item.Response.Class.ToUpperInvariant()))
            .Select(group => Evaluate(results.Questions, [.. group]))
            .OrderBy(c => c.School, StringComparer.OrdinalIgnoreCase)
            .ThenBy(c => GradeNumber(c.Grade))
            .ThenBy(c => c.Grade, StringComparer.OrdinalIgnoreCase)
            .ThenBy(c => c.Class, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <inheritdoc cref="LamaPollClient.CheckAsync"/>
    public Task CheckAsync(CancellationToken cancellationToken = default) => lamaPoll.CheckAsync(cancellationToken);

    /// <param name="questions">All questions of the survey.</param>
    /// <param name="finished">The finished responses of one class.</param>
    private static ClassResults Evaluate(IReadOnlyList<Question> questions, List<ResponseWithAnswers> finished)
    {
        var first = finished[0].Response;
        return new ClassResults(
            first.School,
            first.Grade,
            first.Class,
            finished.Count,
            EvaluateBullying(finished.Select(item => item.Response)),
            ClassReport.Of(questions, [.. finished.Select(item => item.Answers)]));
    }

    private static BullyingEvaluation EvaluateBullying(IEnumerable<SurveyResponse> finished)
    {
        var criteria = Enum.GetValues<BullyingCriterion>();
        var participants = finished
            .Select(BullyingAnswers.Of)
            .Select(answers => new ParticipantAnswers([.. criteria.Where(criterion => criterion.IsMetBy(answers))], answers))
            .Where(participant => participant.MetCriteria.Count > 0)
            .ToList();

        return new BullyingEvaluation(
            participants.Count(participant => participant.MetCriteria.Count == criteria.Length),
            participants);
    }

    /// <summary>Sorts grade 9 before 10. Grades that are no number come first.</summary>
    private static int GradeNumber(string grade) =>
        int.TryParse(grade, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : -1;
}
