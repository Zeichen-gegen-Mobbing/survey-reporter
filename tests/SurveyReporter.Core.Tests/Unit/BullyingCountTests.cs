namespace SurveyReporter.Core.Tests.Unit;

/// <summary>
/// All responses are synthetic.
/// </summary>
public class BullyingCountTests
{
    [Test]
    public async Task OnlyResponsesMeetingAllCriteriaAreSituations()
    {
        var count = Count(
            SyntheticResponse.MeetingAllCriteria(),
            SyntheticResponse.MeetingAllCriteria(("V197", "1"), ("V18", "1"), ("V198", "2"), ("V102", "2")),
            SyntheticResponse.MeetingAllCriteria(("V93", "3")));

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
        var count = Count(SyntheticResponse.MeetingAllCriteria((unansweredVariable, string.Empty)));

        await Assert.That(count.Situations).IsEqualTo(0);
        await Assert.That(count.Frequency + count.Duration + count.PowerImbalance + count.Harm + count.Helplessness).IsEqualTo(4);
    }

    [Test]
    public async Task EachCriterionIsCountedOnItsOwn()
    {
        var count = Count(
            SyntheticResponse.MeetingAllCriteria(),
            SyntheticResponse.With(("V14", "1"), ("V15", "3"), ("V17", "1"), ("V18", "1"), ("V93", "2")),
            SyntheticResponse.With(("V14", "1"), ("V15", "2"), ("V20", "1")),
            SyntheticResponse.With(("V14", "1"), ("V15", "3")),
            SyntheticResponse.With(("V14", "1")));

        await Assert.That(count).IsEqualTo(
            new BullyingCount(Situations: 1, Frequency: 5, Duration: 4, PowerImbalance: 3, Harm: 2, Helplessness: 1));
    }

    [Test]
    public async Task ASingleResponseIsCounted()
    {
        // Maintainer's decision in #11: no minimum class size.
        await Assert.That(Count(SyntheticResponse.MeetingAllCriteria())).IsEqualTo(new BullyingCount(1, 1, 1, 1, 1, 1));
    }

    [Test]
    public async Task ResponsesWithoutAllVariablesAreNotCounted()
    {
        // The questionnaire may have changed, so a count could be wrong without anybody noticing.
        var response = SyntheticResponse.MeetingAllCriteria();
        response.Remove("V93");

        await Assert.That(BullyingCount.Of([SyntheticResponse.MeetingAllCriteria(), response])).IsNull();
    }

    private static BullyingCount Count(params Dictionary<string, string>[] responses) => BullyingCount.Of(responses)!;
}
