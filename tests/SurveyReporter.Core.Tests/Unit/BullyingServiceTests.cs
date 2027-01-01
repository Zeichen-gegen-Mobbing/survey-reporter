using SurveyReporter.Core.Bullying;

namespace SurveyReporter.Core.Tests.Unit;

public class BullyingServiceTests
{
    private static readonly ParticipantAnswers _noAnswers = FakeSurveyClient.NoAnswers;

    private static readonly ParticipantAnswers _allCriteria = _noAnswers with
    {
        Frequency = BullyingFrequency.AtLeastOnceAWeek,
        Duration = BullyingDuration.AtLeastThreeMonths,
        Persons = BullyingPersons.One,
        Characteristics = [PersonCharacteristic.Older],
        Feeling = BullyingFeeling.RatherHurtful,
        FeelsHelpless = false,
        CanStopItAlone = false,
    };

    [Test]
    [Arguments(BullyingFrequency.AtLeastOnceAWeek, true)]
    [Arguments(BullyingFrequency.LessThanOnceAWeek, false)]
    public async Task Frequency(BullyingFrequency frequency, bool met) =>
        await Assert.That(await IsMet(BullyingCriterion.Frequency, _noAnswers with { Frequency = frequency })).IsEqualTo(met);

    [Test]
    [Arguments(BullyingDuration.LessThanOneMonth, false)]
    [Arguments(BullyingDuration.AtLeastOneMonth, true)]
    [Arguments(BullyingDuration.AtLeastThreeMonths, true)]
    public async Task Duration(BullyingDuration duration, bool met) =>
        await Assert.That(await IsMet(BullyingCriterion.Duration, _noAnswers with { Duration = duration })).IsEqualTo(met);

    [Test]
    public async Task PowerImbalanceWithSeveralPersons() =>
        await Assert.That(await IsMet(BullyingCriterion.PowerImbalance, _noAnswers with { Persons = BullyingPersons.Several })).IsTrue();

    [Test]
    [Arguments(null, false)]
    [Arguments(PersonCharacteristic.None, false)]
    [Arguments(PersonCharacteristic.Stronger, true)]
    [Arguments(PersonCharacteristic.Older, true)]
    [Arguments(PersonCharacteristic.MorePopular, true)]
    [Arguments(PersonCharacteristic.Smarter, true)]
    [Arguments(PersonCharacteristic.Other, true)]
    public async Task PowerImbalanceWithOnePersonNeedsACharacteristic(PersonCharacteristic? characteristic, bool met) =>
        await Assert.That(await IsMet(
            BullyingCriterion.PowerImbalance,
            _noAnswers with { Persons = BullyingPersons.One, Characteristics = characteristic is { } known ? [known] : [] })).IsEqualTo(met);

    [Test]
    [Arguments(BullyingFeeling.Hurtful, true)]
    [Arguments(BullyingFeeling.RatherHurtful, true)]
    [Arguments(BullyingFeeling.Normal, false)]
    [Arguments(BullyingFeeling.RatherFun, false)]
    [Arguments(BullyingFeeling.Fun, false)]
    public async Task Harm(BullyingFeeling feeling, bool met) =>
        await Assert.That(await IsMet(BullyingCriterion.Harm, _noAnswers with { Feeling = feeling })).IsEqualTo(met);

    [Test]
    [Arguments(true, true, true)]
    [Arguments(true, false, true)]
    [Arguments(false, false, true)]
    [Arguments(false, true, false)]
    [Arguments(true, null, true)]
    [Arguments(null, false, true)]
    public async Task Helplessness(bool? feelsHelpless, bool? canStopItAlone, bool met) =>
        await Assert.That(await IsMet(
            BullyingCriterion.Helplessness,
            _noAnswers with { FeelsHelpless = feelsHelpless, CanStopItAlone = canStopItAlone })).IsEqualTo(met);

    [Test]
    public async Task GivesTheAnswersOfParticipantsWhoMeetAtLeastOneCriterion()
    {
        var nearMiss = _allCriteria with { Characteristics = [PersonCharacteristic.None] };

        var bullying = await Evaluate(_noAnswers, nearMiss, _allCriteria);

        await Assert.That(bullying.Situations).IsEqualTo(1);
        await Assert.That(bullying.Participants.Select(participant => participant.MetCriteria.Count)).IsEquivalentTo([4, 5]);
        await Assert.That(bullying.Participants[0].MetCriteria).DoesNotContain(BullyingCriterion.PowerImbalance);
        await Assert.That(bullying.Participants[0].Answers).IsEqualTo(new BullyingAnswers(
            nearMiss.Frequency,
            nearMiss.Duration,
            nearMiss.Persons,
            nearMiss.Characteristics,
            nearMiss.Feeling,
            nearMiss.FeelsHelpless,
            nearMiss.CanStopItAlone));
    }

    [Test]
    public async Task LeavesOutOtherClasses()
    {
        var bullying = await Evaluate(_allCriteria, _allCriteria with { Class = "b" });

        await Assert.That(bullying.Situations).IsEqualTo(1);
    }

    private static async Task<bool> IsMet(BullyingCriterion criterion, ParticipantAnswers answers) =>
        (await Evaluate(answers)).Participants.Any(participant => participant.MetCriteria.Contains(criterion));

    private static Task<BullyingEvaluation> Evaluate(params ParticipantAnswers[] participants) =>
        new BullyingService(new SurveyService(new FakeSurveyClient([], participants))).EvaluateAsync(FakeSurveyClient.Class7a);
}
