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

    private static async Task<IReadOnlyList<ClassResponses>> CountFinishedByClass(string[] rows)
    {
        var data = string.Concat(rows.Prepend("vFINISHED;vATTR1;vATTR2;vATTR3").Select(row => row + "\n"));
        using var lamaPoll = new FakeLamaPoll("""[{"id":7,"name":"test-survey"}]""", JsonSerializer.Serialize(new { success = true, data }));

        return await new SurveyService(lamaPoll.Client).CountFinishedByClassAsync();
    }
}
