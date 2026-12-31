using SurveyReporter.Core.LamaPoll;

namespace SurveyReporter.Core.Tests.Unit;

public class BullyingAnswersTests
{
    private static readonly SurveyResponse _noAnswers = new("1", "schule-a", "7", "a", "", "", "", "", "", "", "", "", "", "", "", "");

    [Test]
    [Arguments("1", BullyingFrequency.AtLeastOnceAWeek)]
    [Arguments("2", BullyingFrequency.LessThanOnceAWeek)]
    [Arguments("", null)]
    [Arguments("9", null)]
    public async Task Frequency(string code, BullyingFrequency? answer) =>
        await Assert.That(BullyingAnswers.Of(_noAnswers with { Frequency = code }).Frequency).IsEqualTo(answer);

    [Test]
    [Arguments("1", BullyingDuration.LessThanOneMonth)]
    [Arguments("2", BullyingDuration.AtLeastOneMonth)]
    [Arguments("3", BullyingDuration.AtLeastThreeMonths)]
    [Arguments("", null)]
    public async Task Duration(string code, BullyingDuration? answer) =>
        await Assert.That(BullyingAnswers.Of(_noAnswers with { Duration = code }).Duration).IsEqualTo(answer);

    [Test]
    [Arguments("1", BullyingPersons.One)]
    [Arguments("2", BullyingPersons.Several)]
    [Arguments("", null)]
    public async Task Persons(string code, BullyingPersons? answer) =>
        await Assert.That(BullyingAnswers.Of(_noAnswers with { NumberOfPersons = code }).Persons).IsEqualTo(answer);

    [Test]
    public async Task CharacteristicsAreTheChosenOptions()
    {
        var answers = BullyingAnswers.Of(_noAnswers with { IsOlder = "1", IsSmarter = "1" });

        await Assert.That(answers.Characteristics).IsEquivalentTo([PersonCharacteristic.Older, PersonCharacteristic.Smarter]);
    }

    [Test]
    public async Task EachCharacteristicHasItsOwnColumn()
    {
        await Assert.That(Characteristic(_noAnswers with { IsStronger = "1" })).IsEqualTo(PersonCharacteristic.Stronger);
        await Assert.That(Characteristic(_noAnswers with { IsOlder = "1" })).IsEqualTo(PersonCharacteristic.Older);
        await Assert.That(Characteristic(_noAnswers with { IsMorePopular = "1" })).IsEqualTo(PersonCharacteristic.MorePopular);
        await Assert.That(Characteristic(_noAnswers with { IsSmarter = "1" })).IsEqualTo(PersonCharacteristic.Smarter);
        await Assert.That(Characteristic(_noAnswers with { IsSuperiorOtherwise = "1" })).IsEqualTo(PersonCharacteristic.Other);
        await Assert.That(Characteristic(_noAnswers with { HasNoCharacteristic = "1" })).IsEqualTo(PersonCharacteristic.None);
    }

    [Test]
    [Arguments("1", BullyingFeeling.Hurtful)]
    [Arguments("2", BullyingFeeling.RatherHurtful)]
    [Arguments("3", BullyingFeeling.Normal)]
    [Arguments("4", BullyingFeeling.RatherFun)]
    [Arguments("5", BullyingFeeling.Fun)]
    [Arguments("", null)]
    public async Task Feeling(string code, BullyingFeeling? answer) =>
        await Assert.That(BullyingAnswers.Of(_noAnswers with { Feeling = code }).Feeling).IsEqualTo(answer);

    [Test]
    [Arguments("1", true)]
    [Arguments("2", false)]
    [Arguments("", null)]
    public async Task YesOrNo(string code, bool? answer)
    {
        await Assert.That(BullyingAnswers.Of(_noAnswers with { FeelsHelpless = code }).FeelsHelpless).IsEqualTo(answer);
        await Assert.That(BullyingAnswers.Of(_noAnswers with { CanStopItAlone = code }).CanStopItAlone).IsEqualTo(answer);
    }

    private static PersonCharacteristic Characteristic(SurveyResponse response) => BullyingAnswers.Of(response).Characteristics.Single();
}
