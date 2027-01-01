using System.Text.Json;
using SurveyReporter.Core.Bullying;
using SurveyReporter.Core.LamaPoll;
using SurveyReporter.Core.Questions;

namespace SurveyReporter.Core.Tests.Unit;

/// <summary>LamaPoll's question catalog and codes as the models of the core, with synthetic answers; no network.</summary>
public class LamaPollSurveyClientTests
{
    private static readonly string[] _columns =
    [
        "vFINISHED", "vATTR1", "vATTR2", "vATTR3", "V14", "V15", "V197", "V17", "V18", "V19", "V20", "V21", "V42", "V93", "V198", "V102",
        "V1", "V2", "V3", "V4", "V4.1", "V5.C1", "V5.C2", "V6", "V7",
    ];

    private const string Introduction = """
        {"type":"CHOICE","question":{"de":"Read?"},"groups":[{"varnames":["V1"],"codes":["1"],"labels":[{"de":"Yes"}]}]}
        """;

    private const string Single = """
        {"type":"CHOICE","question":{"de":"Single?"},
         "groups":[{"varnames":["V2"],"codes":["1","2"],"labels":[{"de":"Yes"},{"de":"No"}],"items":[{"id":"1","name":[]}]}]}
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
        {"type":"INPUT","question":{"de":"Text?"},"groups":[{"inputType":"MULTILINE","varnames":["V6"],"codes":[""],"labels":[],"items":[{"id":"1","name":[]}]}]}
        """;

    [Test]
    public async Task GivesOnlyTheClassOfUnfinishedResponses()
    {
        var participants = await GetParticipants(
            [],
            [("vFINISHED", "0"), ("vATTR3", "b")],
            [("vFINISHED", ""), ("vATTR1", ""), ("vATTR2", ""), ("vATTR3", "")],
            []);

        await Assert.That(participants.Finished.Select(participant => (participant.School, participant.Grade, participant.Class)))
            .IsEquivalentTo([("schule-a", "7", "a")]);
        await Assert.That(participants.Unfinished)
            .IsEquivalentTo([new SchoolClass("schule-a", "7", "b"), new SchoolClass("", "", "")]);
    }

    [Test]
    public async Task UnknownCodesOfUnfinishedResponsesAreIgnored()
    {
        var participants = await GetParticipants([Single], [("vFINISHED", "0"), ("V14", "9"), ("V198", "3"), ("V2", "9")], []);

        await Assert.That(participants.Finished).HasSingleItem();
        await Assert.That(participants.Unfinished).HasSingleItem();
    }

    [Test]
    public async Task LoadsTheSurveyIdAndTheQuestionsOnce()
    {
        using var lamaPoll = LamaPoll([Single], []);
        var client = new LamaPollSurveyClient(lamaPoll.Client);

        await client.GetParticipantsAsync();
        await client.GetQuestionsAsync();

        await Assert.That(lamaPoll.Requests.Count).IsEqualTo(3);
    }

    [Test]
    [Arguments("1", BullyingFrequency.AtLeastOnceAWeek)]
    [Arguments("2", BullyingFrequency.LessThanOnceAWeek)]
    [Arguments("", null)]
    public async Task Frequency(string code, BullyingFrequency? answer) =>
        await Assert.That((await GetParticipant(("V14", code))).Frequency).IsEqualTo(answer);

    [Test]
    [Arguments("1", BullyingDuration.LessThanOneMonth)]
    [Arguments("2", BullyingDuration.AtLeastOneMonth)]
    [Arguments("3", BullyingDuration.AtLeastThreeMonths)]
    [Arguments("", null)]
    public async Task Duration(string code, BullyingDuration? answer) =>
        await Assert.That((await GetParticipant(("V15", code))).Duration).IsEqualTo(answer);

    [Test]
    [Arguments("1", BullyingPersons.One)]
    [Arguments("2", BullyingPersons.Several)]
    [Arguments("", null)]
    public async Task Persons(string code, BullyingPersons? answer) =>
        await Assert.That((await GetParticipant(("V197", code))).Persons).IsEqualTo(answer);

    [Test]
    [Arguments("V17", PersonCharacteristic.Stronger)]
    [Arguments("V18", PersonCharacteristic.Older)]
    [Arguments("V19", PersonCharacteristic.MorePopular)]
    [Arguments("V20", PersonCharacteristic.Smarter)]
    [Arguments("V21", PersonCharacteristic.Other)]
    [Arguments("V42", PersonCharacteristic.None)]
    public async Task EachCharacteristicHasItsOwnColumn(string column, PersonCharacteristic characteristic) =>
        await Assert.That((await GetParticipant((column, "1"))).Characteristics).IsEquivalentTo([characteristic]);

    [Test]
    public async Task CharacteristicsAreTheChosenOptions() =>
        await Assert.That((await GetParticipant(("V18", "1"), ("V20", "1"))).Characteristics)
            .IsEquivalentTo([PersonCharacteristic.Older, PersonCharacteristic.Smarter]);

    [Test]
    [Arguments("1", BullyingFeeling.Hurtful)]
    [Arguments("2", BullyingFeeling.RatherHurtful)]
    [Arguments("3", BullyingFeeling.Normal)]
    [Arguments("4", BullyingFeeling.RatherFun)]
    [Arguments("5", BullyingFeeling.Fun)]
    [Arguments("", null)]
    public async Task Feeling(string code, BullyingFeeling? answer) =>
        await Assert.That((await GetParticipant(("V93", code))).Feeling).IsEqualTo(answer);

    [Test]
    [Arguments("1", true)]
    [Arguments("2", false)]
    [Arguments("", null)]
    public async Task YesOrNo(string code, bool? answer)
    {
        await Assert.That((await GetParticipant(("V198", code))).FeelsHelpless).IsEqualTo(answer);
        await Assert.That((await GetParticipant(("V102", code))).CanStopItAlone).IsEqualTo(answer);
    }

    [Test]
    [Arguments("V14", "0")]
    [Arguments("V15", "4")]
    [Arguments("V197", "SECRET")]
    [Arguments("V17", "0")]
    [Arguments("V93", "9")]
    [Arguments("V198", "3")]
    public async Task AnUnknownCodeOfABullyingQuestionIsAnError(string column, string code)
    {
        var exception = await Assert.That(async () => await GetParticipant((column, code))).Throws<SurveyProviderException>();

        await Assert.That(exception!.Error).IsEqualTo(SurveyProviderError.UnexpectedData);
        await Assert.That(exception.Message).Contains(column);
        await Assert.That(exception.ToString()).DoesNotContain("SECRET");
    }

    [Test]
    [Arguments(Single, "V2")]
    [Arguments(Multiple, "V3")]
    [Arguments(Matrix, "V5.C1")]
    public async Task AnUnknownCodeOfAQuestionOfTheCatalogIsAnError(string question, string column)
    {
        var exception = await Assert.That(async () => await GetParticipants([question], [(column, "SECRET")])).Throws<SurveyProviderException>();

        await Assert.That(exception!.Error).IsEqualTo(SurveyProviderError.UnexpectedData);
        await Assert.That(exception.Message).Contains(column);
        await Assert.That(exception.ToString()).DoesNotContain("SECRET");
    }

    [Test]
    public async Task SingleChoiceGivesTheOptionOfTheCode()
    {
        var question = (SingleChoiceQuestion)await GetQuestion(Single);
        var answer = (ChoiceAnswer)await GetAnswer(Single, ("V2", "2"));

        await Assert.That(question.Options.Select(option => option.Text)).IsEquivalentTo(["Yes", "No"]);
        await Assert.That(answer.Question.Key).IsEqualTo(question.Key);
        await Assert.That(answer.Options).IsEquivalentTo([question.Options[1]]);
    }

    [Test]
    public async Task MultipleChoiceGivesTheOptionsOfTheColumnsAndTheOwnText()
    {
        var question = (MultipleChoiceQuestion)await GetQuestion(Multiple);
        var answer = (ChoiceAnswer)await GetAnswer(Multiple, ("V3", "1"), ("V4", "1"), ("V4.1", " Synthetic text "));

        await Assert.That(answer.Options).IsEquivalentTo(question.Options);
        await Assert.That(answer.Texts).IsEquivalentTo(["Synthetic text"]);
    }

    [Test]
    public async Task AMatrixGivesOnlyTheAnsweredRows()
    {
        var question = (MatrixQuestion)await GetQuestion(Matrix);
        var answer = (MatrixAnswer)await GetAnswer(Matrix, ("V5.C2", "1"));

        await Assert.That(question.Rows.Select(row => row.Text)).IsEquivalentTo(["Row 1", "Row 2"]);
        var row = answer.Rows.Single();
        await Assert.That(row.Question.Text).IsEqualTo("Row 2");
        await Assert.That(row.Options.Single().Text).IsEqualTo("often");
    }

    [Test]
    public async Task FreeTextIsTrimmed()
    {
        var answer = (FreeTextAnswer)await GetAnswer(FreeText, ("V6", " Synthetic text "));

        await Assert.That(answer.Question.Text).IsEqualTo("Text?");
        await Assert.That(answer.Texts).IsEquivalentTo(["Synthetic text"]);
    }

    [Test]
    public async Task FreeTextHasAnEntryPerField()
    {
        const string twoFields = """
            {"type":"INPUT","question":{"de":"Text?"},"groups":[{"inputType":"SINGLELINE","varnames":["V6","V7"]}]}
            """;

        var answer = (FreeTextAnswer)await GetAnswer(twoFields, ("V6", " "), ("V7", "Synthetic text"));

        await Assert.That(answer.Texts).IsEquivalentTo(["", "Synthetic text"], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task QuestionsWithoutAnAnswerGiveNone()
    {
        var participants = await GetParticipants([Single, Multiple, Matrix, FreeText], [("V6", " ")]);

        await Assert.That(participants.Finished.Single().Answers).IsEmpty();
    }

    [Test]
    public async Task LeavesOutWhetherTheIntroductionWasRead()
    {
        using var lamaPoll = LamaPoll([Introduction], []);

        await Assert.That(await new LamaPollSurveyClient(lamaPoll.Client).GetQuestionsAsync()).IsEmpty();
    }

    [Test]
    public async Task SortsTheQuestionsByPageAndPosition()
    {
        using var lamaPoll = LamaPoll([AtPosition(2, 1, FreeText), AtPosition(1, 2, Matrix), AtPosition(1, 1, Single)], []);

        var questions = await new LamaPollSurveyClient(lamaPoll.Client).GetQuestionsAsync();

        await Assert.That(questions.Select(question => question.Text))
            .IsEquivalentTo(["Single?", "Matrix?", "Text?"], TUnit.Assertions.Enums.CollectionOrdering.Matching);

        static string AtPosition(int page, int position, string question) =>
            question.Trim().Insert(1, $"\"pagePosition\":{page},\"position\":{position},");
    }

    [Test]
    [Arguments("""{"type":"RANKING","question":{"de":"?"},"groups":[{"varnames":["V6"],"codes":["1"],"labels":[{"de":"a"}]}]}""", "an unknown type")]
    [Arguments("""{"type":"INPUT","question":{"de":"?"},"groups":[{"inputType":"UPLOAD","varnames":["V6"],"codes":[]}]}""", "an unknown input")]
    [Arguments("""{"type":"INPUT","question":{"de":"?"},"groups":[{"inputType":"SINGLELINE","varnames":null}]}""", "no column")]
    [Arguments("""{"type":"CHOICE","question":{"de":"?"},"groups":[{"varnames":["V6"],"codes":["1","2"],"labels":[{"de":"a"}]}]}""", "a missing label")]
    [Arguments("""{"type":"MATRIX","question":{"de":"?"},"groups":[{"varnames":["V6"],"codes":["1"],"labels":[{"de":"a"}],"items":[]}]}""", "a missing row")]
    [Arguments("""{"type":"INPUT","question":{"en":"?"},"groups":[{"inputType":"SINGLELINE","varnames":["V6"],"codes":[]}]}""", "no German text")]
    [Arguments("""{"type":"INPUT","question":{"de":"?"},"groups":[{"inputType":"SINGLELINE","varnames":["V999"],"codes":[]}]}""", "no column with the answers")]
    [Arguments("""{"type":"INPUT","question":"?","groups":[{"inputType":"SINGLELINE","varnames":["V6"]}]}""", "a text that is not per language")]
    [Arguments("""{"type":"INPUT","groups":[{"inputType":"SINGLELINE","varnames":["V6"]}]}""", "no question")]
    [Arguments("""{"type":"INPUT","question":null,"groups":[{"inputType":"SINGLELINE","varnames":["V6"]}]}""", "a null question")]
    [Arguments("""{"type":"MATRIX","question":{"de":"?"},"groups":[{"varnames":["V6"],"codes":["1"],"labels":[{"de":"a"}],"items":[{"name":[]}]}]}""", "a row without a name")]
    [Arguments("""{"type":"MATRIX","question":{"de":"?"},"groups":[{"varnames":["V6"],"codes":["1"],"labels":[{"de":"a"}],"items":[{"name":["x"]}]}]}""", "a name that is a list")]
    [Arguments("""{"type":"MATRIX","question":{"de":"?"},"groups":[null]}""", "a null group")]
    [Arguments("""{"type":"MATRIX","question":{"de":"?"},"groups":[{"varnames":[null],"codes":["1"],"labels":[{"de":"a"}],"items":[{"name":{"de":"Row"}}]}]}""", "a null column")]
    [Arguments("""{"type":"MATRIX","question":{"de":"?"},"groups":[{"varnames":["V6"],"codes":[null],"labels":[{"de":"a"}],"items":[{"name":{"de":"Row"}}]}]}""", "a null code")]
    [Arguments("""{"type":"MATRIX","question":{"de":"?"},"groups":[{"varnames":["V6"],"codes":["1"],"labels":[null],"items":[{"name":{"de":"Row"}}]}]}""", "a null label")]
    [Arguments("""{"type":"MATRIX","question":{"de":"?"},"groups":[{"varnames":["V6"],"codes":["1"],"labels":[{"de":"a"}],"items":[null]}]}""", "a null row")]
    [Arguments("null", "a null entry")]
    public async Task QuestionsThatCannotBeEvaluatedAreAnError(string question, string reason)
    {
        var exception = await Assert.That(async () => await GetParticipants([question], [("V6", "SECRET")])).Throws<SurveyProviderException>();

        await Assert.That(exception!.Error).IsEqualTo(SurveyProviderError.UnexpectedData).Because(reason);
        await Assert.That(exception.ToString()).DoesNotContain("SECRET").Because(reason);
    }

    private static async Task<QuestionInformation> GetQuestion(string question)
    {
        using var lamaPoll = LamaPoll([question], []);
        return (await new LamaPollSurveyClient(lamaPoll.Client).GetQuestionsAsync()).Single();
    }

    private static async Task<Answer> GetAnswer(string question, params (string Column, string Value)[] response) =>
        (await GetParticipants([question], response)).Finished.Single().Answers.Single();

    private static async Task<ParticipantAnswers> GetParticipant(params (string Column, string Value)[] response) =>
        (await GetParticipants([], response)).Finished.Single();

    private static async Task<SurveyParticipants> GetParticipants(string[] questions, params (string Column, string Value)[][] responses)
    {
        using var lamaPoll = LamaPoll(questions, responses);
        return await new LamaPollSurveyClient(lamaPoll.Client).GetParticipantsAsync();
    }

    /// <summary>The responses are finished and from class 7a if they don't say otherwise.</summary>
    private static FakeLamaPoll LamaPoll(string[] questions, (string Column, string Value)[][] responses)
    {
        var rows = responses.Select(response =>
        {
            var values = new Dictionary<string, string> { ["vFINISHED"] = "1", ["vATTR1"] = "schule-a", ["vATTR2"] = "7", ["vATTR3"] = "a" };
            foreach (var (column, value) in response)
            {
                values[column] = value;
            }

            return string.Join(';', _columns.Select(column => values.GetValueOrDefault(column, "")));
        });
        var data = string.Concat(rows.Prepend(string.Join(';', _columns)).Select(row => row + "\n"));
        return new FakeLamaPoll(
            """[{"id":7,"name":"test-survey"}]""",
            $"[{string.Join(',', questions)}]",
            JsonSerializer.Serialize(new { success = true, data }));
    }
}
