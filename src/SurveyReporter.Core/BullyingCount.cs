namespace SurveyReporter.Core;

/// <summary>
/// The bullying count of a selection of responses, e.g. a class.
/// </summary>
/// <param name="Situations">Number of responses that meet all criteria.</param>
/// <param name="PerCriterion">Number of responses that meet each criterion on its own. Contains every criterion.</param>
public sealed record BullyingCount(int Situations, IReadOnlyDictionary<BullyingCriterion, int> PerCriterion)
{
    /// <summary>
    /// Counts the given responses, see <see cref="BullyingCriteria"/>. The caller passes only finished responses of the selection.
    /// </summary>
    public static BullyingCount Of(IReadOnlyCollection<IReadOnlyDictionary<string, string>> responses)
    {
        var criteria = Enum.GetValues<BullyingCriterion>();
        var metPerResponse = responses.Select(BullyingCriteria.MetBy).ToList();

        return new BullyingCount(
            metPerResponse.Count(met => met.Count == criteria.Length),
            criteria.ToDictionary(criterion => criterion, criterion => metPerResponse.Count(met => met.Contains(criterion))));
    }
}
