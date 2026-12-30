using System.Net;
using System.Text.Json;

namespace SurveyReporter.Core.Tests.Unit;

/// <summary>The LamaPoll client against synthetic answers in the documented format; no network.</summary>
public class LamaPollClientTests
{
    private const string BullyingColumns = "V14;V15;V197;V17;V18;V19;V20;V21;V42;V93;V198;V102";
    private const string NoAnswers = ";;;;;;;;;;;;";
    private const string Header = "vID;vFINISHED;vATTR1;vATTR2;vATTR3;V57;V1;" + BullyingColumns + "\n";
    private const string Polls = """[{"id":6,"name":"test-survey-old"},{"id":7,"name":"test-survey"}]""";
    private const string NoQuestions = "[]";

    [Test]
    public async Task ReadsTheExportOfTheConfiguredSurvey()
    {
        using var lamaPoll = new FakeLamaPoll(Polls, NoQuestions, Csv($"{Header}1;1;schule-a;7;a;;2{NoAnswers}\n2;0;schule-b;8;;;3{NoAnswers}\n"));

        var responses = await ReadResponses(lamaPoll);

        await Assert.That(responses).IsEquivalentTo(
            [Unanswered("1", "schule-a", "7", "a"), Unanswered("0", "schule-b", "8", "")]);
        await Assert.That(lamaPoll.Requests.Select(request => request.RequestUri!.AbsoluteUri).ToList()).IsEquivalentTo(
        [
            "https://lamapoll.test/api/v2/polls?search=test-survey&limit=1000",
            "https://lamapoll.test/api/v2/polls/7/questions?limit=1000",
            "https://lamapoll.test/api/v2/polls/7/legacyResults?delimiter=%3B",
        ]);
    }

    [Test]
    public async Task SendsTheKeyAsBearerTokenOnly()
    {
        using var lamaPoll = new FakeLamaPoll(Polls, NoQuestions, Csv(Header));

        await lamaPoll.Client.GetResultsAsync();

        foreach (var request in lamaPoll.Requests)
        {
            await Assert.That(request.Headers.Authorization?.ToString()).IsEqualTo("Bearer [API_KEY]");
            await Assert.That(request.RequestUri!.AbsoluteUri).DoesNotContain("API_KEY");
        }
    }

    [Test]
    [Arguments("\n")]
    [Arguments("\r\n")]
    [Arguments("\r")]
    public async Task ReadsFreeTextWithEverythingThatCsvHasToQuote(string lineEnd)
    {
        // The row after the free text must still be read correctly.
        const string freeText = "\"free; \"\"text\"\"\n1;1;schule-x;\"";
        var data = $"{Header}1;1;\"schule;\"\"ä\"\"\";7;a;{freeText};1{NoAnswers}\n2;1;schule-b;8;b;{freeText};1{NoAnswers}\n";
        using var lamaPoll = new FakeLamaPoll(Polls, NoQuestions, Csv(data.Replace("\n", lineEnd, StringComparison.Ordinal)));

        await Assert.That(await ReadResponses(lamaPoll)).IsEquivalentTo(
            [Unanswered("1", "schule;\"ä\"", "7", "a"), Unanswered("1", "schule-b", "8", "b")]);
    }

    [Test]
    public async Task ReadsAnExportAsWideAsTheRealOne()
    {
        // The real export has 145 columns; the values are synthetic.
        var names = string.Join(';', Enumerable.Range(1, 139).Select(number => $"V{number}").Append("V197").Append("V198"));
        var answers = string.Join(';', Enumerable.Repeat("2", 141));
        var rows = string.Concat(Enumerable.Repeat($"1;schule-a;7;a;{answers}\n", 1000));
        using var lamaPoll = new FakeLamaPoll(Polls, NoQuestions, Csv($"vFINISHED;vATTR1;vATTR2;vATTR3;{names}\n{rows}"));

        await Assert.That((await ReadResponses(lamaPoll)).Count(response => response.IsFinished)).IsEqualTo(1000);
    }

    [Test]
    public async Task ASurveyWithoutResponsesGivesNoRows()
    {
        using var lamaPoll = new FakeLamaPoll(Polls, NoQuestions, Csv(Header));

        await Assert.That(await ReadResponses(lamaPoll)).IsEmpty();
    }

    [Test]
    [Arguments("[]")]
    [Arguments("""[{"id":6,"name":"test-survey-old"}]""")]
    public async Task FailsIfNoSurveyHasExactlyTheConfiguredName(string polls)
    {
        using var lamaPoll = new FakeLamaPoll(polls);

        await Assert.That(await ErrorOf(lamaPoll)).IsEqualTo(LamaPollError.SurveyNotFound);
    }

    [Test]
    public async Task FailsIfSeveralSurveysHaveTheConfiguredName()
    {
        using var lamaPoll = new FakeLamaPoll("""[{"id":7,"name":"test-survey"},{"id":8,"name":"test-survey"}]""");

        await Assert.That(await ErrorOf(lamaPoll)).IsEqualTo(LamaPollError.SurveyNotUnique);
        await Assert.That(lamaPoll.Requests).HasSingleItem();
    }

    [Test]
    [Arguments(HttpStatusCode.Unauthorized, LamaPollError.AccessDenied)]
    [Arguments(HttpStatusCode.Forbidden, LamaPollError.AccessDenied)]
    [Arguments(HttpStatusCode.TooManyRequests, LamaPollError.Unavailable)]
    [Arguments(HttpStatusCode.InternalServerError, LamaPollError.Unavailable)]
    public async Task ReportsErrorAnswers(HttpStatusCode status, LamaPollError error)
    {
        using var lamaPoll = new FakeLamaPoll((status, "SYNTHETIC-ANSWER"));

        await Assert.That(await ErrorOf(lamaPoll)).IsEqualTo(error);
    }

    [Test]
    public async Task ReportsThatLamaPollIsNotReachable()
    {
        using var unreachable = new FakeLamaPoll(new HttpRequestException("Connection refused (test)."));
        using var timeout = new FakeLamaPoll(new TaskCanceledException("Timeout (test)."));

        await Assert.That(await ErrorOf(unreachable)).IsEqualTo(LamaPollError.Unavailable);
        await Assert.That(await ErrorOf(timeout)).IsEqualTo(LamaPollError.Unavailable);
    }

    [Test]
    public async Task ACancelledRequestIsNoLamaPollError()
    {
        using var lamaPoll = new FakeLamaPoll(Polls);
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.That(async () => await lamaPoll.Client.GetResultsAsync(cancelled.Token))
            .Throws<OperationCanceledException>();
    }

    [Test]
    public async Task NamesMissingColumns()
    {
        using var lamaPoll = new FakeLamaPoll(Polls, NoQuestions, Csv("vFINISHED;vATTR3;OTHER\n1;a;SYNTHETIC-ANSWER\n"));

        var exception = await ExceptionOf(lamaPoll);

        await Assert.That(exception.Error).IsEqualTo(LamaPollError.UnexpectedData);
        await Assert.That(exception.Message).Contains("vATTR1").And.Contains("vATTR2").And.DoesNotContain("vATTR3");
        await Assert.That(exception.ToString()).DoesNotContain("SYNTHETIC").And.DoesNotContain("OTHER");
    }

    [Test]
    [Arguments("""SYNTHETIC-ANSWER""")]
    [Arguments("""{"success":true}""")]
    [Arguments("""{"data":""}""")]
    [Arguments("""{"data":"\n"}""")]
    [Arguments("""{"data":{"SYNTHETIC-ANSWER":1}}""")]
    public async Task UnexpectedAnswersAreAnErrorWithoutTheirContent(string results)
    {
        using var lamaPoll = new FakeLamaPoll(Polls, NoQuestions, results);

        var exception = await ExceptionOf(lamaPoll);

        // NFR-22: exceptions are logged, so they must never contain answers.
        await Assert.That(exception.Error).IsEqualTo(LamaPollError.UnexpectedData);
        await Assert.That(exception.ToString()).DoesNotContain("SYNTHETIC-ANSWER");
    }

    [Test]
    [Arguments("1;1;schule-a;7;a;SYNTHETIC\nSYNTHETIC;1;t;8;b;1\n", "an unquoted line break")]
    [Arguments("1;1;schule-a;7;a;SYNTHETIC\"x;1\n2;1;schule-a;7;a;SYNTHETIC\"x;1\n3;1;schule-a;7;a;;1\n", "stray quotes in unquoted text")]
    [Arguments("1;1;schule-a;7;a;\"SYNTHETIC\"x;1\n", "text after a closing quote")]
    [Arguments("1;1;schule-a;7;a;\"SYNTHETIC;1\n2;1;schule-a;7;a;;1\n", "a quote that is never closed")]
    [Arguments("1;SYNTHETIC;1;schule-a;7;a;t;1\n", "an unquoted delimiter before the needed columns")]
    [Arguments("1;1;schule-a;7;a;SYNTHETIC;1;1\n", "an extra column")]
    [Arguments("1;1;SYNTHETIC;7;a\n", "a row cut off after the class")]
    [Arguments("1;1;SYNTHETIC\rx;7;a;t;1\n", "a carriage return within an unquoted value")]
    [Arguments("1;1;\"\"\r\"SYNTHETIC\";7;a;t;1\n", "a carriage return between two quoted values")]
    public async Task MalformedRowsAreAnErrorInsteadOfWrongCounts(string rows, string reason)
    {
        // Without the defect, the rows would have all columns.
        var csv = Csv(Header + rows.Replace("1\n", "1" + NoAnswers + "\n", StringComparison.Ordinal));
        using var lamaPoll = new FakeLamaPoll(Polls, NoQuestions, csv);

        var exception = await ExceptionOf(lamaPoll);

        await Assert.That(exception.Error).IsEqualTo(LamaPollError.UnexpectedData).Because(reason);
        await Assert.That(exception.ToString()).DoesNotContain("SYNTHETIC").Because(reason);
        await Assert.That(exception.ToString()).DoesNotContain("schule-a").Because(reason);
    }

    [Test]
    public async Task AMissingBullyingQuestionIsAnError()
    {
        using var lamaPoll = new FakeLamaPoll(Polls, NoQuestions, Csv("vFINISHED;vATTR1;vATTR2;vATTR3;" + BullyingColumns.Replace(";V93", "", StringComparison.Ordinal) + "\n"));

        var exception = await ExceptionOf(lamaPoll);

        await Assert.That(exception.Error).IsEqualTo(LamaPollError.UnexpectedData);
        await Assert.That(exception.Message).Contains("V93");
    }

    [Test]
    public async Task ReadsTheQuestionsInTheOrderOfTheSurveyWithTheAnswers()
    {
        const string questions = """
            [
              {"pagePosition":2,"position":1,"question":{"de":"Text?"},"type":"INPUT",
               "groups":[{"inputType":"MULTILINE","varnames":["V57"],"codes":[""],"labels":{},"items":[]}]},
              {"pagePosition":1,"position":2,"question":{"de":"Matrix?"},"type":"MATRIX",
               "groups":[{"varnames":["V5.C1","V5.C2"],"codes":["1","2"],"labels":[{"de":"oft"},{"de":"nie"}],
                 "items":[{"id":"1","name":{"de":"Zeile 1"}},{"id":"2","name":{"de":"Zeile 2"}}]}]},
              {"pagePosition":1,"position":1,"question":{"de":"Auswahl?"},"type":"CHOICE",
               "groups":[{"varnames":["V39","V40"],"codes":["1","1"],"labels":[{"de":"Freunde"},{"de":"andere:"}],"items":[]},
                 {"inputType":"SINGLELINE","varnames":["V40.1"],"codes":["1"],"labels":[],"items":[]}]}
            ]
            """;
        using var lamaPoll = new FakeLamaPoll(
            Polls,
            questions,
            Csv($"vFINISHED;vATTR1;vATTR2;vATTR3;{BullyingColumns};V57;V5.C1;V5.C2;V39;V40;V40.1\n1;schule-a;7;a{NoAnswers};\"a;\nb\";1;2;;1;c\n"));

        var results = await lamaPoll.Client.GetResultsAsync();

        await Assert.That(results.Questions.Select(question => question.Text).ToList())
            .IsEquivalentTo(["Auswahl?", "Matrix?", "Text?"], TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(results.Questions[0].Groups[0].Labels).IsEquivalentTo(["Freunde", "andere:"]);
        await Assert.That(results.Questions[0].Groups[1].IsFreeText).IsTrue();
        await Assert.That(results.Questions[1].Groups[0].Items).IsEquivalentTo(["Zeile 1", "Zeile 2"]);
        var answers = results.Responses.Single().Answers;
        await Assert.That(answers["V57"]).IsEqualTo("a;\nb");
        await Assert.That(answers["V5.C2"]).IsEqualTo("2");
        await Assert.That(answers["V39"]).IsEqualTo("");
    }

    [Test]
    [Arguments("""{"type":"RANKING","question":{"de":"?"},"groups":[{"varnames":["V57"],"codes":["1"],"labels":[{"de":"a"}]}]}""", "an unknown type")]
    [Arguments("""{"type":"INPUT","question":{"de":"?"},"groups":[{"inputType":"UPLOAD","varnames":["V57"],"codes":[]}]}""", "an unknown input")]
    [Arguments("""{"type":"CHOICE","question":{"de":"?"},"groups":[{"varnames":["V57"],"codes":["1","2"],"labels":[{"de":"a"}]}]}""", "a missing label")]
    [Arguments("""{"type":"INPUT","question":{"en":"?"},"groups":[{"inputType":"SINGLELINE","varnames":["V57"],"codes":[]}]}""", "no German text")]
    [Arguments("""{"type":"INPUT","question":{"de":"?"},"groups":[{"inputType":"SINGLELINE","varnames":["V999"],"codes":[]}]}""", "no column with the answers")]
    public async Task QuestionsThatCannotBeEvaluatedAreAnError(string question, string reason)
    {
        using var lamaPoll = new FakeLamaPoll(Polls, $"[{question}]", Csv($"{Header}1;1;schule-a;7;a;SYNTHETIC;1{NoAnswers}\n"));

        var exception = await ExceptionOf(lamaPoll);

        await Assert.That(exception.Error).IsEqualTo(LamaPollError.UnexpectedData).Because(reason);
        await Assert.That(exception.ToString()).DoesNotContain("SYNTHETIC").Because(reason);
    }

    private static async Task<List<SurveyResponse>> ReadResponses(FakeLamaPoll lamaPoll) =>
        [.. (await lamaPoll.Client.GetResultsAsync()).Responses.Select(item => item.Response)];

    private static SurveyResponse Unanswered(string finished, string school, string grade, string name) =>
        new(finished, school, grade, name, "", "", "", "", "", "", "", "", "", "", "", "");

    private static async Task<LamaPollError> ErrorOf(FakeLamaPoll lamaPoll) => (await ExceptionOf(lamaPoll)).Error;

    private static async Task<LamaPollException> ExceptionOf(FakeLamaPoll lamaPoll)
    {
        try
        {
            await lamaPoll.Client.GetResultsAsync();
        }
        catch (LamaPollException exception)
        {
            return exception;
        }

        throw new InvalidOperationException("The client reported no error.");
    }

    private static string Csv(string data) => JsonSerializer.Serialize(new { success = true, code = 200, data });
}
