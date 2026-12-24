namespace SurveyReporter.Core.Tests.Unit;

/// <summary>
/// All responses are synthetic.
/// </summary>
public class BullyingCountTests
{
    [Test]
    public async Task OnlyResponsesMeetingAllCriteriaAreSituations()
    {
        var count = BullyingCount.Of(
        [
            SyntheticResponse.MeetingAllCriteria(),
            SyntheticResponse.MeetingAllCriteria(("V197", "1"), ("V18", "1"), ("V198", "2"), ("V102", "2")),
            SyntheticResponse.MeetingAllCriteria(("V93", "3")),
            SyntheticResponse.With(),
        ]);

        await Assert.That(count.Situations).IsEqualTo(2);
    }

    [Test]
    [Arguments("V14")]
    [Arguments("V15")]
    [Arguments("V197")]
    [Arguments("V93")]
    [Arguments("V198")]
    public async Task ResponseMissingOneCriterionIsNoSituation(string unansweredVariable)
    {
        var count = BullyingCount.Of([SyntheticResponse.MeetingAllCriteria((unansweredVariable, string.Empty))]);

        await Assert.That(count.Situations).IsEqualTo(0);
        await Assert.That(count.PerCriterion.Values.Sum()).IsEqualTo(4);
    }

    [Test]
    public async Task EachCriterionIsCountedOnItsOwn()
    {
        var count = BullyingCount.Of(
        [
            SyntheticResponse.MeetingAllCriteria(),
            SyntheticResponse.With(("V14", "1"), ("V15", "3"), ("V17", "1"), ("V18", "1"), ("V93", "2")),
            SyntheticResponse.With(("V14", "1"), ("V15", "2"), ("V20", "1")),
            SyntheticResponse.With(("V14", "1"), ("V15", "3")),
            SyntheticResponse.With(("V14", "1")),
        ]);

        await Assert.That(count.PerCriterion[BullyingCriterion.Frequency]).IsEqualTo(5);
        await Assert.That(count.PerCriterion[BullyingCriterion.Duration]).IsEqualTo(4);
        await Assert.That(count.PerCriterion[BullyingCriterion.PowerImbalance]).IsEqualTo(3);
        await Assert.That(count.PerCriterion[BullyingCriterion.Harm]).IsEqualTo(2);
        await Assert.That(count.PerCriterion[BullyingCriterion.Helplessness]).IsEqualTo(1);
    }

    [Test]
    public async Task NoResponsesCountAsZeroForEveryCriterion()
    {
        var count = BullyingCount.Of([]);

        await Assert.That(count.Situations).IsEqualTo(0);
        await Assert.That(count.PerCriterion.Keys).IsEquivalentTo(Enum.GetValues<BullyingCriterion>());
        await Assert.That(count.PerCriterion.Values.Sum()).IsEqualTo(0);
    }

    [Test]
    [Arguments("V14")]
    [Arguments("V15")]
    [Arguments("V197")]
    [Arguments("V17")]
    [Arguments("V18")]
    [Arguments("V19")]
    [Arguments("V20")]
    [Arguments("V21")]
    [Arguments("V93")]
    [Arguments("V198")]
    [Arguments("V102")]
    public async Task VariableThatIsNotInTheDataIsMissing(string variable)
    {
        var response = SyntheticResponse.MeetingAllCriteria();
        response.Remove(variable);

        await Assert.That(BullyingCount.Of([response]).MissingVariables).IsEquivalentTo([variable]);
    }

    [Test]
    public async Task VariableThatIsNotInEveryResponseIsMissing()
    {
        var response = SyntheticResponse.MeetingAllCriteria();
        response.Remove("V93");

        var count = BullyingCount.Of([SyntheticResponse.MeetingAllCriteria(), response]);

        await Assert.That(count.MissingVariables).IsEquivalentTo(["V93"]);
    }

    [Test]
    public async Task UnansweredVariablesAreNotMissing()
    {
        await Assert.That(BullyingCount.Of([SyntheticResponse.With()]).MissingVariables).IsEmpty();
    }

    [Test]
    public async Task VariableThatNeverMeetsACriterionIsNotNeeded()
    {
        var response = SyntheticResponse.MeetingAllCriteria();
        response.Remove("V42");

        await Assert.That(BullyingCount.Of([response]).MissingVariables).IsEmpty();
    }

    [Test]
    public async Task NoResponsesHaveNoMissingVariables()
    {
        await Assert.That(BullyingCount.Of([]).MissingVariables).IsEmpty();
    }
}
