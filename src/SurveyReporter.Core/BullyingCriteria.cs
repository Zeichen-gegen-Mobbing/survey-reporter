namespace SurveyReporter.Core;

/// <summary>
/// The bullying criteria that a response meets. The rules and answer codes come from issue #11. A question that was
/// skipped never meets a criterion.
/// </summary>
/// <param name="Frequency">Affected at least once a week.</param>
/// <param name="Duration">For at least one month.</param>
/// <param name="PowerImbalance">By several persons, or by one who is superior in some way.</param>
/// <param name="Harm">Hurtful or rather hurtful.</param>
/// <param name="Helplessness">Feels helpless or can't stop it alone.</param>
public sealed record BullyingCriteria(bool Frequency, bool Duration, bool PowerImbalance, bool Harm, bool Helplessness)
{
    /// <summary>All five criteria are met, so the response counts as one bullying situation.</summary>
    public bool IsSituation => Frequency && Duration && PowerImbalance && Harm && Helplessness;

    public static BullyingCriteria Of(SurveyResponse response) => new(
        Frequency: response.Frequency is "1",
        Duration: response.Duration is "2" or "3",
        PowerImbalance: response.NumberOfPersons is "2"
            || response.IsStronger is "1"
            || response.IsOlder is "1"
            || response.IsMorePopular is "1"
            || response.IsSmarter is "1"
            || response.IsSuperiorOtherwise is "1",
        Harm: response.Feeling is "1" or "2",
        Helplessness: response.FeelsHelpless is "1" || response.CanStopItAlone is "2");
}
