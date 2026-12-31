using SurveyReporter.Core.LamaPoll;

namespace SurveyReporter.Core.Tests.Unit;

public class BullyingCriteriaTests
{
    private static readonly SurveyResponse _noAnswers = new("1", "schule-a", "7", "a", "", "", "", "", "", "", "", "", "", "", "", "");

    [Test]
    [Arguments("1", true)]
    [Arguments("2", false)]
    public async Task Frequency(string code, bool met) =>
        await Assert.That(IsMet(BullyingCriterion.Frequency, _noAnswers with { Frequency = code })).IsEqualTo(met);

    [Test]
    [Arguments("1", false)]
    [Arguments("2", true)]
    [Arguments("3", true)]
    public async Task Duration(string code, bool met) =>
        await Assert.That(IsMet(BullyingCriterion.Duration, _noAnswers with { Duration = code })).IsEqualTo(met);

    [Test]
    public async Task PowerImbalanceWithSeveralPersons() =>
        await Assert.That(IsMet(BullyingCriterion.PowerImbalance, _noAnswers with { NumberOfPersons = "2" })).IsTrue();

    [Test]
    public async Task PowerImbalanceWithOnePersonNeedsACharacteristic()
    {
        var onePerson = _noAnswers with { NumberOfPersons = "1" };

        await Assert.That(IsMet(BullyingCriterion.PowerImbalance, onePerson)).IsFalse();
        await Assert.That(IsMet(BullyingCriterion.PowerImbalance, onePerson with { HasNoCharacteristic = "1" })).IsFalse();
        await Assert.That(IsMet(BullyingCriterion.PowerImbalance, onePerson with { IsStronger = "1" })).IsTrue();
        await Assert.That(IsMet(BullyingCriterion.PowerImbalance, onePerson with { IsOlder = "1" })).IsTrue();
        await Assert.That(IsMet(BullyingCriterion.PowerImbalance, onePerson with { IsMorePopular = "1" })).IsTrue();
        await Assert.That(IsMet(BullyingCriterion.PowerImbalance, onePerson with { IsSmarter = "1" })).IsTrue();
        await Assert.That(IsMet(BullyingCriterion.PowerImbalance, onePerson with { IsSuperiorOtherwise = "1" })).IsTrue();
    }

    [Test]
    [Arguments("1", true)]
    [Arguments("2", true)]
    [Arguments("3", false)]
    [Arguments("4", false)]
    [Arguments("5", false)]
    public async Task Harm(string code, bool met) =>
        await Assert.That(IsMet(BullyingCriterion.Harm, _noAnswers with { Feeling = code })).IsEqualTo(met);

    [Test]
    [Arguments("1", "1", true)]
    [Arguments("1", "2", true)]
    [Arguments("2", "2", true)]
    [Arguments("2", "1", false)]
    [Arguments("1", "", true)]
    [Arguments("", "2", true)]
    public async Task Helplessness(string feelsHelpless, string canStopItAlone, bool met) =>
        await Assert.That(IsMet(
            BullyingCriterion.Helplessness,
            _noAnswers with { FeelsHelpless = feelsHelpless, CanStopItAlone = canStopItAlone })).IsEqualTo(met);

    [Test]
    public async Task QuestionsWithoutAnAnswerMeetNoCriterion()
    {
        var met = Enum.GetValues<BullyingCriterion>().Where(criterion => IsMet(criterion, _noAnswers));

        await Assert.That(met).IsEmpty();
    }

    private static bool IsMet(BullyingCriterion criterion, SurveyResponse response) =>
        criterion.IsMetBy(BullyingAnswers.Of(response));
}
