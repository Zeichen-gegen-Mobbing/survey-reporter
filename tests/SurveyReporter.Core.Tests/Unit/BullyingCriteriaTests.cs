namespace SurveyReporter.Core.Tests.Unit;

/// <summary>
/// All responses are synthetic.
/// </summary>
public class BullyingCriteriaTests
{
    [Test]
    [Arguments("V14", "1", BullyingCriterion.Frequency)]
    [Arguments("V15", "2", BullyingCriterion.Duration)]
    [Arguments("V15", "3", BullyingCriterion.Duration)]
    [Arguments("V197", "2", BullyingCriterion.PowerImbalance)]
    [Arguments("V17", "1", BullyingCriterion.PowerImbalance)]
    [Arguments("V18", "1", BullyingCriterion.PowerImbalance)]
    [Arguments("V19", "1", BullyingCriterion.PowerImbalance)]
    [Arguments("V20", "1", BullyingCriterion.PowerImbalance)]
    [Arguments("V21", "1", BullyingCriterion.PowerImbalance)]
    [Arguments("V93", "1", BullyingCriterion.Harm)]
    [Arguments("V93", "2", BullyingCriterion.Harm)]
    [Arguments("V198", "1", BullyingCriterion.Helplessness)]
    [Arguments("V102", "2", BullyingCriterion.Helplessness)]
    public async Task AnswerMeetsOnlyItsCriterion(string variable, string code, BullyingCriterion criterion)
    {
        var met = BullyingCriteria.MetBy(SyntheticResponse.With((variable, code)));

        await Assert.That(met).IsEquivalentTo([criterion]);
    }

    [Test]
    [Arguments("V14", "2")]
    [Arguments("V15", "1")]
    [Arguments("V197", "1")]
    [Arguments("V17", "0")]
    [Arguments("V18", "0")]
    [Arguments("V19", "0")]
    [Arguments("V20", "0")]
    [Arguments("V21", "0")]
    [Arguments("V42", "1")]
    [Arguments("V93", "3")]
    [Arguments("V93", "4")]
    [Arguments("V93", "5")]
    [Arguments("V198", "2")]
    [Arguments("V102", "1")]
    public async Task OtherAnswerMeetsNoCriterion(string variable, string code)
    {
        await Assert.That(BullyingCriteria.MetBy(SyntheticResponse.With((variable, code)))).IsEmpty();
    }

    [Test]
    public async Task UnansweredResponseMeetsNoCriterion()
    {
        await Assert.That(BullyingCriteria.MetBy(SyntheticResponse.With())).IsEmpty();
    }

    [Test]
    public async Task ResponseWithoutTheVariablesMeetsNoCriterion()
    {
        await Assert.That(BullyingCriteria.MetBy(new Dictionary<string, string>())).IsEmpty();
    }

    // LamaPoll documents -1 and -2 as usual codes for unanswered questions. Which one it uses here isn't verified.
    [Test]
    [Arguments("")]
    [Arguments("0")]
    [Arguments("-1")]
    [Arguments("-2")]
    public async Task SkippedQuestionsNeverMeetACriterion(string code)
    {
        var response = SyntheticResponse.With([.. BullyingCriteria.Variables.Select(variable => (variable, code))]);

        await Assert.That(BullyingCriteria.MetBy(response)).IsEmpty();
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

        await Assert.That(BullyingCriteria.MissingVariables([SyntheticResponse.With(), response])).IsEquivalentTo([variable]);
    }

    [Test]
    public async Task UnansweredOrUnneededVariablesAreNotMissing()
    {
        // V42 ("none of these") never meets a criterion.
        var response = SyntheticResponse.With();
        response.Remove("V42");

        await Assert.That(BullyingCriteria.MissingVariables([response])).IsEmpty();
    }

    [Test]
    public async Task NoResponsesHaveNoMissingVariables()
    {
        await Assert.That(BullyingCriteria.MissingVariables([])).IsEmpty();
    }

    [Test]
    [Arguments("V197", "1", "V17", "1", BullyingCriterion.PowerImbalance)]
    [Arguments("V197", "2", "V17", "1", BullyingCriterion.PowerImbalance)]
    [Arguments("V42", "1", "V21", "1", BullyingCriterion.PowerImbalance)]
    [Arguments("V198", "2", "V102", "2", BullyingCriterion.Helplessness)]
    [Arguments("V198", "1", "V102", "1", BullyingCriterion.Helplessness)]
    [Arguments("V198", "1", "V102", "2", BullyingCriterion.Helplessness)]
    public async Task OneOfTwoQuestionsIsEnough(
        string variable, string code, string otherVariable, string otherCode, BullyingCriterion criterion)
    {
        var met = BullyingCriteria.MetBy(SyntheticResponse.With((variable, code), (otherVariable, otherCode)));

        await Assert.That(met).IsEquivalentTo([criterion]);
    }

    [Test]
    public async Task ResponseCanMeetAllCriteria()
    {
        await Assert.That(BullyingCriteria.MetBy(SyntheticResponse.MeetingAllCriteria()))
            .IsEquivalentTo(Enum.GetValues<BullyingCriterion>());
    }
}
