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
        var classes = await GetClasses(
        [
            $"1;schule-a;7;a;{NoCriteria}",
            $"1;schule-a;7;a;{AllButPowerImbalance}",
            $"1;schule-a;7;a;{NoAnswers}",
            $"1;schule-a;7;a;{AllCriteria}",
        ]);

        var bullying = classes.Single().Bullying;
        await Assert.That(classes.Single().FinishedResponses).IsEqualTo(4);
        await Assert.That(bullying.Situations).IsEqualTo(1);
        await Assert.That(bullying.Participants.Select(participant => participant.MetCriteria.Count)).IsEquivalentTo([4, 5]);
        var nearMiss = bullying.Participants.Single(participant => participant.MetCriteria.Count == 4);
        await Assert.That(nearMiss.MetCriteria).DoesNotContain(BullyingCriterion.PowerImbalance);
        await Assert.That(nearMiss.Answers.Characteristics).IsEquivalentTo([PersonCharacteristic.None]);
    }

    [Test]
    public async Task EvaluatesEveryClassOnItsOwn()
    {
        var classes = await GetClasses(
            [
                .. Enumerable.Repeat($"1;schule-a;7;a;{AllCriteria}", 9),
                $"1;Schule-A;7;A;{NoCriteria}",
                $"0;schule-a;7;a;{AllCriteria}",
                .. Enumerable.Repeat($"1;schule-a;7;b;{NoCriteria}", 5),
                $"1;schule-b;7;a;{AllCriteria}",
            ],
            """
            [{"pagePosition":1,"position":1,"question":{"de":"Wie oft?"},"type":"CHOICE",
              "groups":[{"varnames":["V14"],"codes":["1","2"],"labels":[{"de":"oft"},{"de":"selten"}]}]}]
            """);

        await Assert.That(classes.Select(c => c.Bullying.Situations).ToList())
            .IsEquivalentTo([9, 0, 1], TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(classes[0].Report.Questions.Single().Options)
            .IsEquivalentTo([new ReportOption("oft", 90, 9), new ReportOption("selten", 10, 1)]);
        await Assert.That(classes[1].Report.Questions.Single().Options)
            .IsEquivalentTo([new ReportOption("oft", 0, null), new ReportOption("selten", 100, null)]);
        await Assert.That(classes[2].Report.Questions).IsEmpty();
    }

    private static async Task<List<ClassResponses>> CountFinishedByClass(string[] rows)
    {
        var classes = await GetClasses([.. rows.Select(row => $"{row};{NoAnswers}")]);
        return [.. classes.Select(c => new ClassResponses(c.School, c.Grade, c.Class, c.FinishedResponses))];
    }

    private static async Task<IReadOnlyList<ClassResults>> GetClasses(string[] rows, string questions = "[]")
    {
        var data = string.Concat(rows.Prepend("vFINISHED;vATTR1;vATTR2;vATTR3" + BullyingColumns).Select(row => row + "\n"));
        using var lamaPoll = new FakeLamaPoll(
            """[{"id":7,"name":"test-survey"}]""", questions, JsonSerializer.Serialize(new { success = true, data }));
        return await new SurveyService(lamaPoll.Client).GetClassesAsync();
    }

    private sealed record ClassResponses(string School, string Grade, string Class, int FinishedResponses);
}
