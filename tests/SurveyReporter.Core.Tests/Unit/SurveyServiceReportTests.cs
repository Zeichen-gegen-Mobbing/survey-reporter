using System.Text.Json;

namespace SurveyReporter.Core.Tests.Unit;

/// <summary>The anonymity rules and percentages of the report, with synthetic answers.</summary>
public class SurveyServiceReportTests
{
    private const string BullyingColumns = "V14;V15;V197;V17;V18;V19;V20;V21;V42;V93;V198;V102";
    private static readonly string[] _variables = ["V1", "V2", "V3", "V4", "V4.1", "V5.C1", "V5.C2", "V6"];

    private const string Introduction = """
        {"type":"CHOICE","question":{"de":"Read?"},"groups":[{"varnames":["V1"],"codes":["1"],"labels":[{"de":"Yes"}]}]}
        """;

    private const string Single = """
        {"type":"CHOICE","question":{"de":"Single?"},
         "groups":[{"varnames":["V2"],"codes":["1","2"],"labels":[{"de":"Yes"},{"de":"No"}]}]}
        """;

    private const string Multiple = """
        {"type":"CHOICE","question":{"de":"Multiple?"},
         "groups":[{"varnames":["V3","V4"],"codes":["1","1"],"labels":[{"de":"Friends"},{"de":"other:"}]},
           {"inputType":"SINGLELINE","varnames":["V4.1"],"codes":["1"]}]}
        """;

    private const string Matrix = """
        {"type":"MATRIX","question":{"de":"Matrix?"},
         "groups":[{"varnames":["V5.C1","V5.C2"],"codes":["1","2"],"labels":[{"de":"often"},{"de":"never"}],
           "items":[{"name":{"de":"Row 1"}},{"name":{"de":"Row 2"}}]}]}
        """;

    private const string FreeText = """
        {"type":"INPUT","question":{"de":"Text?"},"groups":[{"inputType":"MULTILINE","varnames":["V6"],"codes":[""]}]}
        """;

    [Test]
    [Arguments(1, AnonymityLevel.NoReport)]
    [Arguments(4, AnonymityLevel.NoReport)]
    [Arguments(5, AnonymityLevel.PercentagesOnly)]
    [Arguments(9, AnonymityLevel.PercentagesOnly)]
    [Arguments(10, AnonymityLevel.Everything)]
    public async Task TheNumberOfFinishedResponsesDecidesOnTheAnonymityLevel(int responses, AnonymityLevel level)
    {
        var report = await GetReport([Single], Repeat(responses, ("V2", "1")));

        await Assert.That(report.AnonymityLevel).IsEqualTo(level);
        await Assert.That(report.Questions.Count).IsEqualTo(level == AnonymityLevel.NoReport ? 0 : 1);
    }

    [Test]
    public async Task FewerThanTenResponsesGiveNeitherCountsNorFreeText()
    {
        var report = await GetReport(
            [Single, Multiple, Matrix, FreeText],
            Repeat(9, ("V2", "1"), ("V4", "1"), ("V4.1", "SECRET"), ("V5.C1", "1"), ("V6", "SECRET")));

        await Assert.That(report.Questions.Select(question => question.Text)).IsEquivalentTo(["Single?", "Multiple?", "Matrix?"]);
        await Assert.That(report.HiddenQuestions).IsEqualTo(0);
        await Assert.That(report.Questions.All(question => question.Answers is null && question.FreeTexts.Count == 0)).IsTrue();
        await Assert.That(report.Questions
            .SelectMany(question => question.Options.Concat(question.Items.SelectMany(item => item.Options)))
            .All(option => option.Count is null)).IsTrue();
    }

    [Test]
    public async Task HidesAndCountsQuestionsWithFewerThanFiveAnswers()
    {
        var report = await GetReport(
            [Single, Multiple, Matrix],
            [
                .. Repeat(4, ("V2", "1"), ("V4", "1"), ("V4.1", "SECRET"), ("V5.C1", "1")),
                .. Repeat(1, ("V5.C2", "1")),
                .. Repeat(5),
            ]);

        // The limit applies to the whole matrix question, not to its rows.
        await Assert.That(report.Questions.Select(question => question.Text)).IsEquivalentTo(["Matrix?"]);
        await Assert.That(report.HiddenQuestions).IsEqualTo(2);
    }

    [Test]
    public async Task KeepsFreeTextQuestionsWithFewerThanFiveAnswers()
    {
        var report = await GetReport([FreeText], [.. Repeat(1, ("V6", " Synthetic text ")), .. Repeat(9, ("V6", " "))]);

        var question = report.Questions.Single();
        await Assert.That(question.Type).IsEqualTo(ReportQuestionType.FreeText);
        await Assert.That(question.FreeTexts).IsEquivalentTo(["Synthetic text"]);
        await Assert.That(report.HiddenQuestions).IsEqualTo(0);
    }

    [Test]
    public async Task PercentagesReferToThoseWhoAnswered()
    {
        var report = await GetReport(
            [Single], [.. Repeat(5, ("V2", "1")), .. Repeat(3, ("V2", "2")), .. Repeat(4)]);

        var question = report.Questions.Single();
        await Assert.That(question.Type).IsEqualTo(ReportQuestionType.SingleChoice);
        await Assert.That(question.Answers).IsEqualTo(8);
        await Assert.That(question.Options).IsEquivalentTo([new ReportOption("Yes", 63, 5), new ReportOption("No", 38, 3)]);
    }

    [Test]
    public async Task MultipleChoiceCountsEveryOptionAndGivesTheOwnTexts()
    {
        var report = await GetReport(
            [Multiple],
            [.. Repeat(6, ("V3", "1")), .. Repeat(2, ("V3", "1"), ("V4", "1"), ("V4.1", "Synthetic text")), .. Repeat(2, ("V4", "1"))]);

        var question = report.Questions.Single();
        await Assert.That(question.Type).IsEqualTo(ReportQuestionType.MultipleChoice);
        await Assert.That(question.Options).IsEquivalentTo([new ReportOption("Friends", 80, 8), new ReportOption("other:", 40, 4)]);
        await Assert.That(question.FreeTexts).IsEquivalentTo(["Synthetic text", "Synthetic text"]);
    }

    [Test]
    public async Task PercentagesOfAMatrixRowReferToThoseWhoAnsweredTheRow()
    {
        var report = await GetReport(
            [Matrix], [.. Repeat(9, ("V5.C1", "1")), .. Repeat(1, ("V5.C1", "2"), ("V5.C2", "2"))]);

        var items = report.Questions.Single().Items;
        await Assert.That(items.Select(item => item.Text)).IsEquivalentTo(["Row 1", "Row 2"]);
        await Assert.That(items[0].Options).IsEquivalentTo([new ReportOption("often", 90, 9), new ReportOption("never", 10, 1)]);
        await Assert.That(items[1].Options).IsEquivalentTo([new ReportOption("often", 0, 0), new ReportOption("never", 100, 1)]);
    }

    [Test]
    public async Task LeavesOutWhetherTheIntroductionWasRead()
    {
        var report = await GetReport([Introduction], Repeat(10, ("V1", "1")));

        await Assert.That(report.Questions).IsEmpty();
        await Assert.That(report.HiddenQuestions).IsEqualTo(0);
    }

    [Test]
    public async Task ShowsTheQuestionsInTheOrderOfTheSurvey()
    {
        var report = await GetReport(
            [AtPosition(2, 1, FreeText), AtPosition(1, 2, Matrix), AtPosition(1, 1, Single)],
            Repeat(10, ("V2", "1"), ("V5.C1", "1"), ("V6", "Synthetic text")));

        await Assert.That(report.Questions.Select(question => question.Text))
            .IsEquivalentTo(["Single?", "Matrix?", "Text?"], TUnit.Assertions.Enums.CollectionOrdering.Matching);

        static string AtPosition(int page, int position, string question) =>
            question.Trim().Insert(1, $"\"pagePosition\":{page},\"position\":{position},");
    }

    [Test]
    public async Task ReadsTextsThatAreNotPerLanguageAndLabelsWithoutTexts()
    {
        var report = await GetReport(
            ["""{"type":"INPUT","question":"Plain?","groups":[{"inputType":"SINGLELINE","varnames":["V6"],"codes":[""],"labels":{}}]}"""],
            Repeat(10));

        await Assert.That(report.Questions.Single().Text).IsEqualTo("Plain?");
    }

    [Test]
    [Arguments("""{"type":"RANKING","question":{"de":"?"},"groups":[{"varnames":["V6"],"codes":["1"],"labels":[{"de":"a"}]}]}""", "an unknown type")]
    [Arguments("""{"type":"INPUT","question":{"de":"?"},"groups":[{"inputType":"UPLOAD","varnames":["V6"],"codes":[]}]}""", "an unknown input")]
    [Arguments("""{"type":"CHOICE","question":{"de":"?"},"groups":[{"varnames":["V6"],"codes":["1","2"],"labels":[{"de":"a"}]}]}""", "a missing label")]
    [Arguments("""{"type":"INPUT","question":{"en":"?"},"groups":[{"inputType":"SINGLELINE","varnames":["V6"],"codes":[]}]}""", "no German text")]
    [Arguments("""{"type":"INPUT","question":{"de":"?"},"groups":[{"inputType":"SINGLELINE","varnames":["V999"],"codes":[]}]}""", "no column with the answers")]
    public async Task QuestionsThatCannotBeEvaluatedAreAnError(string question, string reason)
    {
        var exception = await Assert.That(async () => await GetReport([question], Repeat(1, ("V6", "SECRET")))).Throws<SurveyProviderException>();

        await Assert.That(exception!.Error).IsEqualTo(SurveyProviderError.UnexpectedData).Because(reason);
        await Assert.That(exception.ToString()).DoesNotContain("SECRET").Because(reason);
    }

    /// <summary>The report of the only class.</summary>
    private static async Task<ClassReport> GetReport(string[] questions, string[] rows)
    {
        var data = string.Concat(rows
            .Prepend($"vFINISHED;vATTR1;vATTR2;vATTR3;{BullyingColumns};{string.Join(';', _variables)}")
            .Select(row => row + "\n"));
        using var lamaPoll = new FakeLamaPoll(
            """[{"id":7,"name":"test-survey"}]""",
            $"[{string.Join(',', questions)}]",
            JsonSerializer.Serialize(new { success = true, data }));
        return (await new SurveyService(lamaPoll.Client).GetClassesAsync()).Single().Report;
    }

    /// <summary>The same finished response several times.</summary>
    private static string[] Repeat(int count, params (string Variable, string Value)[] answers)
    {
        var values = answers.ToDictionary(answer => answer.Variable, answer => answer.Value);
        var row = $"1;schule-a;7;a;;;;;;;;;;;;;{string.Join(';', _variables.Select(variable => values.GetValueOrDefault(variable, "")))}";
        return [.. Enumerable.Repeat(row, count)];
    }
}
