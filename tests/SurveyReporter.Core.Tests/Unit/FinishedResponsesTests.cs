namespace SurveyReporter.Core.Tests.Unit;

/// <summary>Synthetic responses only.</summary>
public class FinishedResponsesTests
{
    [Test]
    public async Task CountsFinishedResponsesPerSchoolGradeAndClass()
    {
        var classes = FinishedResponses.CountByClass(
        [
            Response("schule-a", "7", "a"),
            Response("schule-a", "7", "a"),
            Response("schule-a", "7", "b"),
            Response("schule-b", "7", "a"),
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
        var classes = FinishedResponses.CountByClass(
        [
            Response("schule-a", "7", "a"),
            Response("schule-a", "7", "a", finished: "0"),
            Response("schule-b", "7", "a", finished: ""),
        ]);

        await Assert.That(classes).IsEquivalentTo([new ClassResponses("schule-a", "7", "a", 1)]);
    }

    [Test]
    public async Task KeepsResponsesWithoutGradeOrClassAsTheirOwnGroup()
    {
        var classes = FinishedResponses.CountByClass(
        [
            Response("schule-a", "", ""),
            Response("schule-a", "7", ""),
            Response("schule-a", "7", "a"),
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
        var classes = FinishedResponses.CountByClass([Response("schule-a", "7", "a"), Response("Schule-A", "7", "A")]);

        await Assert.That(classes).IsEquivalentTo([new ClassResponses("schule-a", "7", "a", 2)]);
    }

    [Test]
    public async Task SortsBySchoolThenGradeAsNumberThenClass()
    {
        var classes = FinishedResponses.CountByClass(
        [
            Response("schule-b", "5", "a"),
            Response("schule-a", "10", "a"),
            Response("schule-a", "9", "b"),
            Response("schule-a", "9", "a"),
        ]);

        await Assert.That(classes.Select(c => $"{c.School} {c.Grade}{c.Class}").ToList())
            .IsEquivalentTo(["schule-a 9a", "schule-a 9b", "schule-a 10a", "schule-b 5a"], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task NoResponsesGiveNoClasses()
    {
        await Assert.That(FinishedResponses.CountByClass([])).IsEmpty();
    }

    private static Dictionary<string, string> Response(string school, string grade, string schoolClass, string finished = "1") => new()
    {
        ["vFINISHED"] = finished,
        ["vATTR1"] = school,
        ["vATTR2"] = grade,
        ["vATTR3"] = schoolClass,
    };
}
