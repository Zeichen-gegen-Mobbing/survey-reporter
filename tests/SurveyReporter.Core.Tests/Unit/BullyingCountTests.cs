namespace SurveyReporter.Core.Tests.Unit;

/// <summary>
/// All responses are synthetic.
/// </summary>
public class BullyingCountTests
{
    [Test]
    public async Task OnlyResponsesMeetingAllCriteriaAreSituations()
    {
        var count = CountWithUnanswered(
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
        var count = CountWithUnanswered(SyntheticResponse.MeetingAllCriteria((unansweredVariable, string.Empty)));

        await Assert.That(count.Situations).IsEqualTo(0);
        await Assert.That(count.Frequency + count.Duration + count.PowerImbalance + count.Harm + count.Helplessness).IsEqualTo(4);
    }

    [Test]
    public async Task EachCriterionIsCountedOnItsOwn()
    {
        var count = CountWithUnanswered(
            SyntheticResponse.MeetingAllCriteria(),
            SyntheticResponse.With(("V14", "1"), ("V15", "3"), ("V17", "1"), ("V18", "1"), ("V93", "2")),
            SyntheticResponse.With(("V14", "1"), ("V15", "2"), ("V20", "1")),
            SyntheticResponse.With(("V14", "1"), ("V15", "3")),
            SyntheticResponse.With(("V14", "1")));

        await Assert.That(count).IsEqualTo(
            new BullyingCount(Situations: 1, Frequency: 5, Duration: 4, PowerImbalance: 3, Harm: 2, Helplessness: 1));
    }

    [Test]
    public async Task TooFewResponsesAreNotCounted()
    {
        var responses = Enumerable.Repeat(SyntheticResponse.MeetingAllCriteria(), BullyingCount.MinimumResponses).ToList();

        await Assert.That(BullyingCount.Of(responses)?.Situations).IsEqualTo(BullyingCount.MinimumResponses);
        await Assert.That(BullyingCount.Of(responses.Skip(1).ToList())).IsNull();
        await Assert.That(BullyingCount.Of([])).IsNull();
    }

    [Test]
    public async Task ResponsesWithoutAllVariablesAreNotCounted()
    {
        // The questionnaire may have changed, so a count could be wrong without anybody noticing.
        var responses = Enumerable.Range(0, BullyingCount.MinimumResponses).Select(_ => SyntheticResponse.MeetingAllCriteria()).ToList();
        responses.ForEach(response => response.Remove("V93"));

        await Assert.That(BullyingCount.Of(responses)).IsNull();
    }

    /// <summary>Counts the responses together with enough unanswered ones.</summary>
    private static BullyingCount CountWithUnanswered(params Dictionary<string, string>[] responses) =>
        BullyingCount.Of([.. responses, .. Enumerable.Repeat(SyntheticResponse.With(), BullyingCount.MinimumResponses)])!;
}
