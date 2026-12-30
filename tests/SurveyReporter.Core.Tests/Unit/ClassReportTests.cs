namespace SurveyReporter.Core.Tests.Unit;

/// <summary>The anonymity rules and percentages of the report, with synthetic answers.</summary>
public class ClassReportTests
{
    private static readonly string[] _variables = ["V1", "V2", "V3", "V4", "V4.1", "V5.C1", "V5.C2", "V6"];

    private static readonly Question _introduction = new(
        "Read?", QuestionType.Choice, [new QuestionGroup(IsFreeText: false, ["V1"], ["1"], ["Yes"], [])]);

    private static readonly Question _single = new(
        "Single?", QuestionType.Choice, [new QuestionGroup(IsFreeText: false, ["V2"], ["1", "2"], ["Yes", "No"], [])]);

    private static readonly Question _multiple = new(
        "Multiple?",
        QuestionType.Choice,
        [
            new QuestionGroup(IsFreeText: false, ["V3", "V4"], ["1", "1"], ["Friends", "other:"], []),
            new QuestionGroup(IsFreeText: true, ["V4.1"], ["1"], [], []),
        ]);

    private static readonly Question _matrix = new(
        "Matrix?",
        QuestionType.Matrix,
        [new QuestionGroup(IsFreeText: false, ["V5.C1", "V5.C2"], ["1", "2"], ["often", "never"], ["Row 1", "Row 2"])]);

    private static readonly Question _freeText = new(
        "Text?", QuestionType.Input, [new QuestionGroup(IsFreeText: true, ["V6"], [], [], [])]);

    [Test]
    [Arguments(0, ReportContent.None)]
    [Arguments(4, ReportContent.None)]
    [Arguments(5, ReportContent.PercentagesOnly)]
    [Arguments(9, ReportContent.PercentagesOnly)]
    [Arguments(10, ReportContent.Full)]
    public async Task TheNumberOfFinishedResponsesDecidesOnTheContent(int responses, ReportContent content)
    {
        var report = ClassReport.Of([_single], Repeat(responses, ("V2", "1")));

        await Assert.That(report.Content).IsEqualTo(content);
        await Assert.That(report.FinishedResponses).IsEqualTo(responses);
        await Assert.That(report.Questions.Count).IsEqualTo(content == ReportContent.None ? 0 : 1);
    }

    [Test]
    public async Task FewerThanTenResponsesGiveNeitherCountsNorFreeText()
    {
        var report = ClassReport.Of(
            [_single, _multiple, _matrix, _freeText],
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
        var report = ClassReport.Of(
            [_single, _multiple, _matrix],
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
        var report = ClassReport.Of([_freeText], [.. Repeat(1, ("V6", " Synthetic text ")), .. Repeat(9, ("V6", " "))]);

        var question = report.Questions.Single();
        await Assert.That(question.Type).IsEqualTo(ReportQuestionType.FreeText);
        await Assert.That(question.FreeTexts).IsEquivalentTo(["Synthetic text"]);
        await Assert.That(report.HiddenQuestions).IsEqualTo(0);
    }

    [Test]
    public async Task PercentagesReferToThoseWhoAnswered()
    {
        var report = ClassReport.Of(
            [_single], [.. Repeat(5, ("V2", "1")), .. Repeat(3, ("V2", "2")), .. Repeat(4)]);

        var question = report.Questions.Single();
        await Assert.That(question.Type).IsEqualTo(ReportQuestionType.SingleChoice);
        await Assert.That(question.Answers).IsEqualTo(8);
        await Assert.That(question.Options).IsEquivalentTo([new ReportOption("Yes", 63, 5), new ReportOption("No", 38, 3)]);
    }

    [Test]
    public async Task MultipleChoiceCountsEveryOptionAndGivesTheOwnTexts()
    {
        var report = ClassReport.Of(
            [_multiple],
            [.. Repeat(6, ("V3", "1")), .. Repeat(2, ("V3", "1"), ("V4", "1"), ("V4.1", "Synthetic text")), .. Repeat(2, ("V4", "1"))]);

        var question = report.Questions.Single();
        await Assert.That(question.Type).IsEqualTo(ReportQuestionType.MultipleChoice);
        await Assert.That(question.Options).IsEquivalentTo([new ReportOption("Friends", 80, 8), new ReportOption("other:", 40, 4)]);
        await Assert.That(question.FreeTexts).IsEquivalentTo(["Synthetic text", "Synthetic text"]);
    }

    [Test]
    public async Task PercentagesOfAMatrixRowReferToThoseWhoAnsweredTheRow()
    {
        var report = ClassReport.Of(
            [_matrix], [.. Repeat(9, ("V5.C1", "1")), .. Repeat(1, ("V5.C1", "2"), ("V5.C2", "2"))]);

        var items = report.Questions.Single().Items;
        await Assert.That(items.Select(item => item.Text)).IsEquivalentTo(["Row 1", "Row 2"]);
        await Assert.That(items[0].Options).IsEquivalentTo([new ReportOption("often", 90, 9), new ReportOption("never", 10, 1)]);
        await Assert.That(items[1].Options).IsEquivalentTo([new ReportOption("often", 0, 0), new ReportOption("never", 100, 1)]);
    }

    [Test]
    public async Task LeavesOutWhetherTheIntroductionWasRead()
    {
        var report = ClassReport.Of([_introduction], Repeat(10, ("V1", "1")));

        await Assert.That(report.Questions).IsEmpty();
        await Assert.That(report.HiddenQuestions).IsEqualTo(0);
    }

    private static List<IReadOnlyDictionary<string, string>> Repeat(int count, params (string Variable, string Value)[] answers)
    {
        var values = _variables.ToDictionary(variable => variable, _ => "");
        foreach (var (variable, value) in answers)
        {
            values[variable] = value;
        }

        return [.. Enumerable.Repeat(values, count)];
    }
}
