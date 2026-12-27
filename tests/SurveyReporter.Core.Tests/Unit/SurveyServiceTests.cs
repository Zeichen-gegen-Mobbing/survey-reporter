using System.Text.Json;

namespace SurveyReporter.Core.Tests.Unit;

public class SurveyServiceTests
{
    [Test]
    public async Task CountsFinishedResponsesPerSchoolGradeAndClass()
    {
        var classes = await CountFinishedByClass(
        [
            "1;schule-a;7;a",
            "1;schule-a;7;a",
            "1;schule-a;7;b",
            "1;schule-b;7;a",
        ]);

        await Assert.That(classes).IsEquivalentTo(
        [
            new ClassResponses("schule-a", "7", "a", 2),
            new ClassResponses("schule-a", "7", "b", 1),
            new ClassResponses("schule-b", "7", "a", 1),
        ]);
    }

    [Test]
    public async Task IgnoresUnfinishedResponses()
    {
        var classes = await CountFinishedByClass(
        [
            "1;schule-a;7;a",
            "0;schule-a;7;a",
            ";schule-b;7;a",
        ]);

        await Assert.That(classes).IsEquivalentTo([new ClassResponses("schule-a", "7", "a", 1)]);
    }

    [Test]
    public async Task KeepsResponsesWithoutGradeOrClassAsTheirOwnGroup()
    {
        var classes = await CountFinishedByClass(
        [
            "1;schule-a;;",
            "1;schule-a;7;",
            "1;schule-a;7;a",
        ]);

        await Assert.That(classes).IsEquivalentTo(
        [
            new ClassResponses("schule-a", "", "", 1),
            new ClassResponses("schule-a", "7", "", 1),
            new ClassResponses("schule-a", "7", "a", 1),
        ]);
    }

    [Test]
    public async Task IgnoresCaseLikeTheManualEvaluation()
    {
        // The maintainer's evaluation script groups without regard to case.
        var classes = await CountFinishedByClass(["1;schule-a;7;a", "1;Schule-A;7;A"]);

        await Assert.That(classes).IsEquivalentTo([new ClassResponses("schule-a", "7", "a", 2)]);
    }

    [Test]
    public async Task SortsBySchoolThenGradeAsNumberThenClass()
    {
        var classes = await CountFinishedByClass(
        [
            "1;schule-b;5;a",
            "1;schule-a;10;a",
            "1;schule-a;9;b",
            "1;schule-a;9;a",
        ]);

        await Assert.That(classes.Select(c => $"{c.School} {c.Grade}{c.Class}").ToList())
            .IsEquivalentTo(["schule-a 9a", "schule-a 9b", "schule-a 10a", "schule-b 5a"], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task NoResponsesGiveNoClasses()
    {
        await Assert.That(await CountFinishedByClass([])).IsEmpty();
    }

    private const string BullyingColumns = ";V14;V15;V197;V17;V18;V19;V20;V21;V42;V93;V198;V102";
    private const string AllCriteria = "1;3;1;;1;;;;;2;2;2";
    private const string AllButPowerImbalance = "1;2;1;;;;;;1;1;1;1";
    private const string NoCriteria = "2;1;1;;;;;;1;5;2;1";
    private const string NoAnswers = ";;;;;;;;;;;";

    [Test]
    public async Task GivesTheAnswersOfParticipantsWhoMeetAtLeastOneCriterion()
    {
        var answers = await GetAnswers(
        [
            $"1;schule-a;7;a;{NoCriteria}",
            $"1;schule-a;7;a;{AllButPowerImbalance}",
            $"1;schule-a;7;a;{NoAnswers}",
            $"1;schule-a;7;a;{AllCriteria}",
        ]);

        await Assert.That(answers.FinishedResponses).IsEqualTo(4);
        await Assert.That(answers.Situations).IsEqualTo(1);
        await Assert.That(answers.UncheckedCriteria).IsEmpty();
        await Assert.That(answers.Participants.Select(participant => participant.MetCriteria.Count)).IsEquivalentTo([4, 5]);
        var nearMiss = answers.Participants.Single(participant => participant.MetCriteria.Count == 4);
        await Assert.That(nearMiss.MetCriteria).DoesNotContain(BullyingCriterion.PowerImbalance);
        await Assert.That(nearMiss.Answers.Characteristics).IsEquivalentTo([PersonCharacteristic.None]);
    }

    [Test]
    public async Task GivesOnlyTheAnswersOfTheClassInFinishedResponses()
    {
        var answers = await GetAnswers(
        [
            $"1;schule-a;7;a;{AllCriteria}",
            $"1;Schule-A;7;A;{AllCriteria}",
            $"0;schule-a;7;a;{AllCriteria}",
            $"1;schule-a;7;b;{AllCriteria}",
            $"1;schule-a;8;a;{AllCriteria}",
            $"1;schule-b;7;a;{AllCriteria}",
        ]);

        await Assert.That(answers.FinishedResponses).IsEqualTo(2);
        await Assert.That(answers.Participants.Count).IsEqualTo(2);
    }

    [Test]
    [Arguments("V14", BullyingCriterion.Frequency)]
    [Arguments("V15", BullyingCriterion.Duration)]
    [Arguments("V197", BullyingCriterion.PowerImbalance)]
    [Arguments("V17", BullyingCriterion.PowerImbalance)]
    [Arguments("V18", BullyingCriterion.PowerImbalance)]
    [Arguments("V19", BullyingCriterion.PowerImbalance)]
    [Arguments("V20", BullyingCriterion.PowerImbalance)]
    [Arguments("V21", BullyingCriterion.PowerImbalance)]
    [Arguments("V42", BullyingCriterion.PowerImbalance)]
    [Arguments("V93", BullyingCriterion.Harm)]
    [Arguments("V198", BullyingCriterion.Helplessness)]
    [Arguments("V102", BullyingCriterion.Helplessness)]
    public async Task ChecksOnlyTheOtherCriteriaIfTheSurveyLacksAQuestion(string missing, BullyingCriterion criterion)
    {
        var columns = (BullyingColumns + ";").Replace($";{missing};", ";OTHER;", StringComparison.Ordinal).TrimEnd(';');

        var answers = await GetAnswers([$"1;schule-a;7;a;{AllCriteria}"], columns);

        await Assert.That(answers.Situations).IsNull();
        await Assert.That(answers.UncheckedCriteria).IsEquivalentTo([criterion]);
        await Assert.That(answers.Participants.Single().MetCriteria.Count).IsEqualTo(4);
        await Assert.That(answers.Participants.Single().MetCriteria).DoesNotContain(criterion);
    }

    private static async Task<IReadOnlyList<ClassResponses>> CountFinishedByClass(string[] rows)
    {
        using var lamaPoll = LamaPollWith(rows);
        return await new SurveyService(lamaPoll.Client).CountFinishedByClassAsync();
    }

    private static async Task<ClassAnswers> GetAnswers(string[] rows, string columns = BullyingColumns)
    {
        using var lamaPoll = LamaPollWith(rows, columns);
        return await new SurveyService(lamaPoll.Client).GetAnswersAsync(new SchoolClass("schule-a", "7", "a"));
    }

    private static FakeLamaPoll LamaPollWith(string[] rows, string moreColumns = "")
    {
        var data = string.Concat(rows.Prepend("vFINISHED;vATTR1;vATTR2;vATTR3" + moreColumns).Select(row => row + "\n"));
        return new FakeLamaPoll("""[{"id":7,"name":"test-survey"}]""", JsonSerializer.Serialize(new { success = true, data }));
    }
}
