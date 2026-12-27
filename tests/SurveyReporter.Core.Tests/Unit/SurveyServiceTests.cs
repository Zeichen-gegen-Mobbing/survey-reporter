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
            new ClassResponses("schule-a", "7", "a", 2, null),
            new ClassResponses("schule-a", "7", "b", 1, null),
            new ClassResponses("schule-b", "7", "a", 1, null),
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

        await Assert.That(classes).IsEquivalentTo([new ClassResponses("schule-a", "7", "a", 1, null)]);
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
            new ClassResponses("schule-a", "", "", 1, null),
            new ClassResponses("schule-a", "7", "", 1, null),
            new ClassResponses("schule-a", "7", "a", 1, null),
        ]);
    }

    [Test]
    public async Task IgnoresCaseLikeTheManualEvaluation()
    {
        // The maintainer's evaluation script groups without regard to case.
        var classes = await CountFinishedByClass(["1;schule-a;7;a", "1;Schule-A;7;A"]);

        await Assert.That(classes).IsEquivalentTo([new ClassResponses("schule-a", "7", "a", 2, null)]);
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

    // The columns V14, V15, V197, V17 to V21, V42, V93, V198 and V102 of a response.
    private const string Situation = "1;3;1;0;1;0;0;0;0;2;2;2";
    private const string FourCriteria = "1;2;1;0;0;0;0;0;1;1;1;1";
    private const string Skipped = "-2;-2;-2;-2;-2;-2;-2;-2;-2;-2;-2;-2";

    [Test]
    public async Task CountsBullyingSituationsPerClassInFinishedResponses()
    {
        var classes = await CountFinishedByClass(
        [
            $"1;schule-a;7;a;{Situation}",
            $"1;schule-a;7;A;{Situation}",
            $"1;schule-a;7;a;{FourCriteria}",
            $"1;schule-a;7;a;{Skipped}",
            $"0;schule-a;7;a;{Situation}",
            $"1;schule-a;7;b;{Situation}",
        ], ";V14;V15;V197;V17;V18;V19;V20;V21;V42;V93;V198;V102");

        await Assert.That(classes).IsEquivalentTo(
        [
            new ClassResponses("schule-a", "7", "a", 4, new BullyingCount(2, Frequency: 3, Duration: 3, PowerImbalance: 2, Harm: 3, Helplessness: 3)),
            new ClassResponses("schule-a", "7", "b", 1, new BullyingCount(1, 1, 1, 1, 1, 1)),
        ]);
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
    public async Task GivesNoBullyingCountIfTheSurveyLacksAQuestion(string missing)
    {
        var header = ";V14;V15;V197;V17;V18;V19;V20;V21;V42;V93;V198;V102;".Replace($";{missing};", ";OTHER;", StringComparison.Ordinal);

        var classes = await CountFinishedByClass([$"1;schule-a;7;a;{Situation}"], header.TrimEnd(';'));

        await Assert.That(classes).IsEquivalentTo([new ClassResponses("schule-a", "7", "a", 1, null)]);
    }

    [Test]
    public async Task NoResponsesGiveNoClasses()
    {
        await Assert.That(await CountFinishedByClass([])).IsEmpty();
    }

    private static async Task<IReadOnlyList<ClassResponses>> CountFinishedByClass(string[] rows, string moreColumns = "")
    {
        var data = string.Concat(rows.Prepend("vFINISHED;vATTR1;vATTR2;vATTR3" + moreColumns).Select(row => row + "\n"));
        using var lamaPoll = new FakeLamaPoll("""[{"id":7,"name":"test-survey"}]""", JsonSerializer.Serialize(new { success = true, data }));

        return await new SurveyService(lamaPoll.Client).CountFinishedByClassAsync();
    }
}
