namespace SurveyReporter.Core.Tests.Unit;

public class ClassServiceTests
{
    [Test]
    public async Task CountsResponsesPerSchoolGradeAndClass()
    {
        var classes = await GetClasses(("schule-a", "7", "a"), ("schule-a", "7", "a"), ("schule-a", "7", "b"), ("schule-b", "7", "a"));

        await Assert.That(classes).IsEquivalentTo(
        [
            new ClassResponses(new SchoolClass("schule-a", "7", "a"), 2),
            new ClassResponses(new SchoolClass("schule-a", "7", "b"), 1),
            new ClassResponses(new SchoolClass("schule-b", "7", "a"), 1),
        ]);
    }

    [Test]
    public async Task KeepsResponsesWithoutGradeOrClassAsTheirOwnGroup()
    {
        var classes = await GetClasses(("schule-a", "", ""), ("schule-a", "7", ""), ("schule-a", "7", "a"));

        await Assert.That(classes).IsEquivalentTo(
        [
            new ClassResponses(new SchoolClass("schule-a", "", ""), 1),
            new ClassResponses(new SchoolClass("schule-a", "7", ""), 1),
            new ClassResponses(new SchoolClass("schule-a", "7", "a"), 1),
        ]);
    }

    [Test]
    public async Task IgnoresCaseLikeTheManualEvaluation()
    {
        // The maintainer's evaluation script groups without regard to case.
        var classes = await GetClasses(("schule-a", "7", "a"), ("Schule-A", "7", "A"));

        await Assert.That(classes).IsEquivalentTo([new ClassResponses(new SchoolClass("schule-a", "7", "a"), 2)]);
    }

    [Test]
    public async Task SortsBySchoolThenGradeAsNumberThenClass()
    {
        var classes = await GetClasses(("schule-b", "5", "a"), ("schule-a", "10", "a"), ("schule-a", "9", "b"), ("schule-a", "9", "a"));

        await Assert.That(classes.Select(c => $"{c.SchoolClass.School} {c.SchoolClass.Grade}{c.SchoolClass.Class}").ToList())
            .IsEquivalentTo(["schule-a 9a", "schule-a 9b", "schule-a 10a", "schule-b 5a"], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task NoResponsesGiveNoClasses() => await Assert.That(await GetClasses()).IsEmpty();

    private static Task<IReadOnlyList<ClassResponses>> GetClasses(params (string School, string Grade, string Class)[] participants) =>
        new ClassService(new SurveyService(new FakeSurveyClient(
            [],
            [.. participants.Select(p => FakeSurveyClient.NoAnswers with { School = p.School, Grade = p.Grade, Class = p.Class })])))
        .GetClassesAsync();
}
