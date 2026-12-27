namespace SurveyReporter.Core;

/// <summary>How many responses of a class meet all <see cref="BullyingCriteria"/> and each of them on its own.</summary>
public sealed record BullyingCount(int Situations, int Frequency, int Duration, int PowerImbalance, int Harm, int Helplessness)
{
    /// <returns><c>null</c> if the survey lacks one of the questions, because the count would be wrong.</returns>
    public static BullyingCount? Of(IReadOnlyCollection<SurveyResponse> responses)
    {
        if (!responses.All(response => response.HasAllBullyingQuestions))
        {
            return null;
        }

        var criteria = responses.Select(BullyingCriteria.Of).ToList();
        return new BullyingCount(
            Situations: criteria.Count(c => c.IsSituation),
            Frequency: criteria.Count(c => c.Frequency),
            Duration: criteria.Count(c => c.Duration),
            PowerImbalance: criteria.Count(c => c.PowerImbalance),
            Harm: criteria.Count(c => c.Harm),
            Helplessness: criteria.Count(c => c.Helplessness));
    }
}
