using SurveyReporter.Core.Reports;

namespace SurveyReporter.Core.Tests.Unit;

/// <summary>The anonymity rules and percentages of the report, with synthetic answers.</summary>
public class ReportServiceTests
{
    private static readonly AnswerOption _yes = new("1", "Yes");
    private static readonly AnswerOption _no = new("2", "No");
    private static readonly AnswerOption _friends = new("friends", "Friends");
    private static readonly AnswerOption _other = new("other", "other:");
    private static readonly ChoiceQuestion _single = new("single", "Single?", [_yes, _no], IsMultipleChoice: false);
    private static readonly ChoiceQuestion _multiple = new("multiple", "Multiple?", [_friends, _other], IsMultipleChoice: true);
    private static readonly ChoiceQuestion _row1 = new("row1", "Row 1", [_yes, _no], IsMultipleChoice: false);
    private static readonly ChoiceQuestion _row2 = new("row2", "Row 2", [_yes, _no], IsMultipleChoice: false);
    private static readonly MatrixQuestion _matrix = new("matrix", "Matrix?", [_row1, _row2]);
    private static readonly FreeTextQuestion _freeText = new("text", "Text?");

    [Test]
    [Arguments(1, AnonymityLevel.NoReport)]
    [Arguments(4, AnonymityLevel.NoReport)]
    [Arguments(5, AnonymityLevel.PercentagesOnly)]
    [Arguments(9, AnonymityLevel.PercentagesOnly)]
    [Arguments(10, AnonymityLevel.Everything)]
    public async Task TheNumberOfFinishedResponsesDecidesOnTheAnonymityLevel(int responses, AnonymityLevel level)
    {
        var report = await CreateReport([_single], Repeat(responses, Chosen(_single, _yes)));

        await Assert.That(report.AnonymityLevel).IsEqualTo(level);
        await Assert.That(report.Questions.Count).IsEqualTo(level == AnonymityLevel.NoReport ? 0 : 1);
    }

    [Test]
    public async Task FewerThanTenResponsesGiveNeitherCountsNorFreeText()
    {
        var report = await CreateReport(
            [_single, _multiple, _matrix, _freeText],
            Repeat(
                9,
                Chosen(_single, _yes),
                new ChoiceAnswer(_multiple, [_other], ["SECRET"]),
                Rows(Chosen(_row1, _yes)),
                new FreeTextAnswer(_freeText, ["SECRET"])));

        await Assert.That(report.Questions.Select(question => question.Text)).IsEquivalentTo(["Single?", "Multiple?", "Matrix?"]);
        await Assert.That(report.HiddenQuestions).IsEqualTo(0);
        await Assert.That(report.Questions.All(question => question.AnswerCount is null && question.FreeTexts.Count == 0)).IsTrue();
        await Assert.That(report.Questions
            .SelectMany(question => question.Options.Concat(question.Rows.SelectMany(row => row.Options)))
            .All(option => option.Count is null)).IsTrue();
    }

    [Test]
    public async Task HidesAndCountsQuestionsWithFewerThanFiveAnswers()
    {
        var report = await CreateReport(
            [_single, _multiple, _matrix],
            [
                .. Repeat(4, Chosen(_single, _yes), new ChoiceAnswer(_multiple, [_other], ["SECRET"]), Rows(Chosen(_row1, _yes))),
                .. Repeat(1, Rows(Chosen(_row2, _yes))),
                .. Repeat(5),
            ]);

        // The limit applies to the whole matrix question, not to its rows.
        await Assert.That(report.Questions.Select(question => question.Text)).IsEquivalentTo(["Matrix?"]);
        await Assert.That(report.HiddenQuestions).IsEqualTo(2);
    }

    [Test]
    public async Task KeepsFreeTextQuestionsWithFewerThanFiveAnswers()
    {
        var report = await CreateReport([_freeText], [.. Repeat(1, new FreeTextAnswer(_freeText, ["Synthetic text"])), .. Repeat(9)]);

        var question = report.Questions.Single();
        await Assert.That(question.Type).IsEqualTo(ReportQuestionType.FreeText);
        await Assert.That(question.FreeTexts).IsEquivalentTo(["Synthetic text"]);
        await Assert.That(report.HiddenQuestions).IsEqualTo(0);
    }

    [Test]
    public async Task PercentagesReferToThoseWhoAnswered()
    {
        var report = await CreateReport(
            [_single], [.. Repeat(5, Chosen(_single, _yes)), .. Repeat(3, Chosen(_single, _no)), .. Repeat(4)]);

        var question = report.Questions.Single();
        await Assert.That(question.Type).IsEqualTo(ReportQuestionType.SingleChoice);
        await Assert.That(question.AnswerCount).IsEqualTo(8);
        await Assert.That(question.Options).IsEquivalentTo([new ReportOption("Yes", 63, 5), new ReportOption("No", 38, 3)]);
    }

    [Test]
    public async Task MultipleChoiceCountsEveryOptionAndGivesTheOwnTexts()
    {
        var report = await CreateReport(
            [_multiple],
            [
                .. Repeat(6, Chosen(_multiple, _friends)),
                .. Repeat(2, new ChoiceAnswer(_multiple, [_friends, _other], ["Synthetic text"])),
                .. Repeat(2, Chosen(_multiple, _other)),
            ]);

        var question = report.Questions.Single();
        await Assert.That(question.Type).IsEqualTo(ReportQuestionType.MultipleChoice);
        await Assert.That(question.Options).IsEquivalentTo([new ReportOption("Friends", 80, 8), new ReportOption("other:", 40, 4)]);
        await Assert.That(question.FreeTexts).IsEquivalentTo(["Synthetic text", "Synthetic text"]);
    }

    [Test]
    public async Task PercentagesOfAMatrixRowReferToThoseWhoAnsweredTheRow()
    {
        var report = await CreateReport(
            [_matrix], [.. Repeat(9, Rows(Chosen(_row1, _yes))), .. Repeat(1, Rows(Chosen(_row1, _no), Chosen(_row2, _no)))]);

        var question = report.Questions.Single();
        await Assert.That(question.Type).IsEqualTo(ReportQuestionType.Matrix);
        await Assert.That(question.Rows.Select(row => row.Text)).IsEquivalentTo(["Row 1", "Row 2"]);
        await Assert.That(question.Rows[0].Options).IsEquivalentTo([new ReportOption("Yes", 90, 9), new ReportOption("No", 10, 1)]);
        await Assert.That(question.Rows[1].Options).IsEquivalentTo([new ReportOption("Yes", 0, 0), new ReportOption("No", 100, 1)]);
    }

    [Test]
    public async Task ShowsTheQuestionsInTheOrderOfTheSurvey()
    {
        var report = await CreateReport([_freeText, _single], Repeat(10, Chosen(_single, _yes), new FreeTextAnswer(_freeText, ["Synthetic text"])));

        await Assert.That(report.Questions.Select(question => question.Text))
            .IsEquivalentTo(["Text?", "Single?"], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task ListsFreeTextsFieldByFieldSoThatThoseOfAParticipantAreApart()
    {
        var report = await CreateReport(
            [_freeText],
            [
                .. Repeat(1, new FreeTextAnswer(_freeText, ["A1", "A2"])),
                .. Repeat(1, new FreeTextAnswer(_freeText, ["", "B2"])),
                .. Repeat(1, new FreeTextAnswer(_freeText, ["C1", ""])),
                .. Repeat(7),
            ]);

        await Assert.That(report.Questions.Single().FreeTexts)
            .IsEquivalentTo(["A1", "C1", "A2", "B2"], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task LeavesOutOtherClasses()
    {
        var report = await CreateReport(
            [_single], [.. Repeat(10, Chosen(_single, _yes)), .. Repeat(5, Chosen(_single, _no)).Select(p => p with { Class = "b" })]);

        await Assert.That(report.Questions.Single().AnswerCount).IsEqualTo(10);
    }

    private static ChoiceAnswer Chosen(ChoiceQuestion question, AnswerOption option) => new(question, [option], []);

    private static MatrixAnswer Rows(params ChoiceAnswer[] rows) => new(_matrix, rows);

    /// <summary>The same participant several times.</summary>
    private static IEnumerable<ParticipantAnswers> Repeat(int count, params Answer[] answers) =>
        Enumerable.Repeat(FakeSurveyClient.NoAnswers with { Answers = answers }, count);

    private static Task<ClassReport> CreateReport(QuestionInformation[] questions, IEnumerable<ParticipantAnswers> participants) =>
        new ReportService(new SurveyService(new FakeSurveyClient(questions, [.. participants]))).CreateReportAsync(FakeSurveyClient.Class7a);
}
