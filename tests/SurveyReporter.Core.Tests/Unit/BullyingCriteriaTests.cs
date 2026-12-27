namespace SurveyReporter.Core.Tests.Unit;

public class BullyingCriteriaTests
{
    private static readonly SurveyResponse _skipped = Skipped("");

    private static readonly SurveyResponse _allMet = _skipped with
    {
        Frequency = "1",
        Duration = "2",
        NumberOfPersons = "2",
        Feeling = "1",
        FeelsHelpless = "1",
    };

    [Test]
    [Arguments("1", true)]
    [Arguments("2", false)]
    public async Task Frequency(string code, bool met) =>
        await Assert.That(BullyingCriteria.Of(_skipped with { Frequency = code }).Frequency).IsEqualTo(met);

    [Test]
    [Arguments("1", false)]
    [Arguments("2", true)]
    [Arguments("3", true)]
    public async Task Duration(string code, bool met) =>
        await Assert.That(BullyingCriteria.Of(_skipped with { Duration = code }).Duration).IsEqualTo(met);

    [Test]
    public async Task PowerImbalanceWithSeveralPersons() =>
        await Assert.That(BullyingCriteria.Of(_skipped with { NumberOfPersons = "2" }).PowerImbalance).IsTrue();

    [Test]
    public async Task PowerImbalanceWithOnePersonNeedsACharacteristic()
    {
        var onePerson = _skipped with
        {
            NumberOfPersons = "1",
            IsStronger = "0",
            IsOlder = "0",
            IsMorePopular = "0",
            IsSmarter = "0",
            IsSuperiorOtherwise = "0",
        };

        await Assert.That(BullyingCriteria.Of(onePerson).PowerImbalance).IsFalse();
        await Assert.That(BullyingCriteria.Of(onePerson with { IsStronger = "1" }).PowerImbalance).IsTrue();
        await Assert.That(BullyingCriteria.Of(onePerson with { IsOlder = "1" }).PowerImbalance).IsTrue();
        await Assert.That(BullyingCriteria.Of(onePerson with { IsMorePopular = "1" }).PowerImbalance).IsTrue();
        await Assert.That(BullyingCriteria.Of(onePerson with { IsSmarter = "1" }).PowerImbalance).IsTrue();
        await Assert.That(BullyingCriteria.Of(onePerson with { IsSuperiorOtherwise = "1" }).PowerImbalance).IsTrue();
    }

    [Test]
    [Arguments("1", true)]
    [Arguments("2", true)]
    [Arguments("3", false)]
    [Arguments("4", false)]
    [Arguments("5", false)]
    public async Task Harm(string code, bool met) =>
        await Assert.That(BullyingCriteria.Of(_skipped with { Feeling = code }).Harm).IsEqualTo(met);

    [Test]
    [Arguments("1", "1", true)]
    [Arguments("1", "2", true)]
    [Arguments("2", "2", true)]
    [Arguments("2", "1", false)]
    [Arguments("1", "", true)]
    [Arguments("", "2", true)]
    public async Task Helplessness(string feelsHelpless, string canStopItAlone, bool met) =>
        await Assert.That(BullyingCriteria.Of(_skipped with { FeelsHelpless = feelsHelpless, CanStopItAlone = canStopItAlone }).Helplessness)
            .IsEqualTo(met);

    // LamaPoll documents -1 and -2 as usual codes for skipped questions. Which value it uses isn't verified.
    [Test]
    [Arguments("")]
    [Arguments("0")]
    [Arguments("-1")]
    [Arguments("-2")]
    public async Task SkippedQuestionsMeetNoCriterion(string code) =>
        await Assert.That(BullyingCriteria.Of(Skipped(code))).IsEqualTo(new BullyingCriteria(false, false, false, false, false));

    [Test]
    public async Task ASituationNeedsAllCriteria()
    {
        await Assert.That(BullyingCriteria.Of(_allMet).IsSituation).IsTrue();
        await Assert.That(BullyingCriteria.Of(_allMet with { Frequency = "" }).IsSituation).IsFalse();
        await Assert.That(BullyingCriteria.Of(_allMet with { Duration = "" }).IsSituation).IsFalse();
        await Assert.That(BullyingCriteria.Of(_allMet with { NumberOfPersons = "" }).IsSituation).IsFalse();
        await Assert.That(BullyingCriteria.Of(_allMet with { Feeling = "" }).IsSituation).IsFalse();
        await Assert.That(BullyingCriteria.Of(_allMet with { FeelsHelpless = "" }).IsSituation).IsFalse();
    }

    private static SurveyResponse Skipped(string code) =>
        new("1", "schule-a", "7", "a", code, code, code, code, code, code, code, code, code, code, code);
}
