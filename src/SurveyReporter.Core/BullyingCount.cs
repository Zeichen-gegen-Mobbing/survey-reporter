namespace SurveyReporter.Core;

/// <summary>
/// The bullying count of a selection of responses, e.g. a class.
/// </summary>
/// <param name="Situations">Number of responses that meet all criteria.</param>
/// <param name="PerCriterion">Number of responses that meet each criterion on its own. Contains every criterion.</param>
/// <param name="MissingVariables">
/// Variables of the criteria that at least one response doesn't contain, not even as an empty answer. If there are any,
/// the questionnaire may have changed and the counts may be wrong: show a warning instead. Always empty without responses.
/// </param>
public sealed record BullyingCount(
    int Situations,
    IReadOnlyDictionary<BullyingCriterion, int> PerCriterion,
    IReadOnlyList<string> MissingVariables)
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
            criteria.ToDictionary(criterion => criterion, criterion => metPerResponse.Count(met => met.Contains(criterion))),
            [.. BullyingCriteria.Variables.Where(variable => responses.Any(response => !response.ContainsKey(variable)))]);
    }
}
