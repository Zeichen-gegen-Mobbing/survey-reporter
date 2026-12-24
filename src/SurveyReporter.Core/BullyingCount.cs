namespace SurveyReporter.Core;

/// <summary>The bullying count of a class.</summary>
/// <param name="Situations">Number of responses that meet all criteria.</param>
/// <param name="Frequency">Number of responses that meet this criterion on its own, like the following ones.</param>
/// <param name="Duration">See <paramref name="Frequency"/>.</param>
/// <param name="PowerImbalance">See <paramref name="Frequency"/>.</param>
/// <param name="Harm">See <paramref name="Frequency"/>.</param>
/// <param name="Helplessness">See <paramref name="Frequency"/>.</param>
public sealed record BullyingCount(int Situations, int Frequency, int Duration, int PowerImbalance, int Harm, int Helplessness)
{
    /// <summary>
    /// With fewer finished responses a class gets no count, because it could tell who is affected.
    /// Proposed, not decided by the maintainer: the same limit as for reports in #10.
    /// </summary>
    public const int MinimumResponses = 5;

    /// <summary>Counts the finished responses of a class, see <see cref="BullyingCriteria"/>.</summary>
    /// <returns><c>null</c> if there are too few responses or variables are missing, so that no wrong count is shown.</returns>
    public static BullyingCount? Of(IReadOnlyCollection<IReadOnlyDictionary<string, string>> finishedResponses)
    {
        if (finishedResponses.Count < MinimumResponses || BullyingCriteria.MissingVariables(finishedResponses).Count > 0)
        {
            return null;
        }

        var metPerResponse = finishedResponses.Select(BullyingCriteria.MetBy).ToList();
        return new BullyingCount(
            metPerResponse.Count(met => met.Count == Enum.GetValues<BullyingCriterion>().Length),
            Meeting(BullyingCriterion.Frequency),
            Meeting(BullyingCriterion.Duration),
            Meeting(BullyingCriterion.PowerImbalance),
            Meeting(BullyingCriterion.Harm),
            Meeting(BullyingCriterion.Helplessness));

        int Meeting(BullyingCriterion criterion) => metPerResponse.Count(met => met.Contains(criterion));
    }
}
