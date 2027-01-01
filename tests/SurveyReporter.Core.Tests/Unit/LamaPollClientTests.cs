using System.Net;
using System.Text.Json;
using SurveyReporter.Core.LamaPoll;

namespace SurveyReporter.Core.Tests.Unit;

/// <summary>The LamaPoll client against synthetic answers in the documented format; no network.</summary>
public class LamaPollClientTests
{
    private const string BullyingColumns = "V14;V15;V197;V17;V18;V19;V20;V21;V42;V93;V198;V102";
    private const string NoAnswers = ";;;;;;;;;;;;";
    private const string Header = "vID;vFINISHED;vATTR1;vATTR2;vATTR3;V57;V1;" + BullyingColumns + "\n";
    private const string Polls = """[{"id":6,"name":"test-survey-old"},{"id":7,"name":"test-survey"}]""";
    private const long SurveyId = 7;

    [Test]
    public async Task FindsTheSurveyWithExactlyTheConfiguredName()
    {
        using var lamaPoll = new FakeLamaPoll(Polls);

        await Assert.That(await lamaPoll.Client.GetSurveyIdAsync()).IsEqualTo(7);
        await Assert.That(UrlOf(lamaPoll)).IsEqualTo("https://lamapoll.test/api/v2/polls?search=test-survey&limit=1000");
    }

    [Test]
    public async Task ReadsTheFinishedResponsesWithAllColumns()
    {
        using var lamaPoll = new FakeLamaPoll(Csv($"{Header}1;1;schule-a;7;a;;2{NoAnswers}\n2;0;schule-b;8;;;3{NoAnswers}\n"));

        var responses = await lamaPoll.Client.GetResponsesAsync(SurveyId);

        await Assert.That(responses.Finished.Select(Class)).IsEquivalentTo([("1", "schule-a", "7", "a")]);
        await Assert.That(responses.Finished[0].Answers["V1"]).IsEqualTo("2");
        await Assert.That(responses.Finished[0].Answers["V57"]).IsEqualTo("");
        await Assert.That(UrlOf(lamaPoll)).IsEqualTo("https://lamapoll.test/api/v2/polls/7/legacyResults?delimiter=%3B");
    }

    [Test]
    public async Task ReadsTheQuestions()
    {
        const string questions = """
            [
              {"pagePosition":2,"position":1,"question":{"de":"Text?"},"type":"INPUT",
               "groups":[{"inputType":"MULTILINE","varnames":["V57"],"codes":[""],"labels":[],"items":[{"id":"1","name":[]}]}]},
              {"pagePosition":1,"position":3,"question":{"de":"Auswahl?"},"type":"CHOICE",
               "groups":[{"varnames":["V39","V40"],"codes":["1","1"],"labels":[{"de":"Freunde"},{"de":"andere:"}],"items":[]}]}
            ]
            """;
        using var lamaPoll = new FakeLamaPoll(questions);

        var (input, choice) = await lamaPoll.Client.GetQuestionsAsync(SurveyId) switch
        {
            [var first, var second] => (first, second),
            _ => throw new InvalidOperationException("Expected two questions."),
        };

        await Assert.That(input.Type).IsEqualTo("INPUT");
        await Assert.That(input.Groups.Single().InputType).IsEqualTo("MULTILINE");
        await Assert.That((choice.PagePosition, choice.Position)).IsEqualTo((1, 3));
        await Assert.That(choice.Text.De).IsEqualTo("Auswahl?");
        await Assert.That(choice.Groups.Single().InputType).IsNull();
        await Assert.That(choice.Groups.Single().Variables).IsEquivalentTo(["V39", "V40"]);
        await Assert.That(choice.Groups.Single().Codes).IsEquivalentTo(["1", "1"]);
        await Assert.That(choice.Groups.Single().Labels.Select(label => label.De)).IsEquivalentTo(["Freunde", "andere:"]);
        await Assert.That(UrlOf(lamaPoll)).IsEqualTo("https://lamapoll.test/api/v2/polls/7/questions?limit=1000");
    }

    [Test]
    public async Task ReadsNullLikeAnEmptyList()
    {
        using var lamaPoll = new FakeLamaPoll("""[{"question":{"de":"?"},"type":null,"groups":[{"varnames":null,"codes":null,"labels":null,"items":null}]}]""");

        var group = (await lamaPoll.Client.GetQuestionsAsync(SurveyId)).Single().Groups.Single();

        await Assert.That(group.Variables).IsEmpty();
        await Assert.That(group.Codes).IsEmpty();
    }

    [Test]
    public async Task SendsTheKeyAsBearerTokenOnly()
    {
        using var lamaPoll = new FakeLamaPoll(Polls);

        await lamaPoll.Client.GetSurveyIdAsync();

        var request = lamaPoll.Requests.Single();
        await Assert.That(request.Headers.Authorization?.ToString()).IsEqualTo("Bearer [API_KEY]");
        await Assert.That(request.RequestUri!.AbsoluteUri).DoesNotContain("API_KEY");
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
        using var lamaPoll = new FakeLamaPoll(Csv(data.Replace("\n", lineEnd, StringComparison.Ordinal)));

        var responses = await lamaPoll.Client.GetResponsesAsync(SurveyId);

        await Assert.That(responses.Finished.Select(Class)).IsEquivalentTo([("1", "schule;\"ä\"", "7", "a"), ("1", "schule-b", "8", "b")]);
        await Assert.That(responses.Finished[0].Answers["V57"]).IsEqualTo($"free; \"text\"{lineEnd}1;1;schule-x;");
    }

    [Test]
    public async Task ReadsAnExportAsWideAsTheRealOne()
    {
        // The real export has 145 columns; the values are synthetic.
        var names = string.Join(';', Enumerable.Range(1, 139).Select(number => $"V{number}").Append("V197").Append("V198"));
        var answers = string.Join(';', Enumerable.Repeat("2", 141));
        var rows = string.Concat(Enumerable.Repeat($"1;schule-a;7;a;{answers}\n", 1000));
        using var lamaPoll = new FakeLamaPoll(Csv($"vFINISHED;vATTR1;vATTR2;vATTR3;{names}\n{rows}"));

        await Assert.That((await lamaPoll.Client.GetResponsesAsync(SurveyId)).Finished.Count).IsEqualTo(1000);
    }

    [Test]
    public async Task ASurveyWithoutResponsesGivesNoRows()
    {
        using var lamaPoll = new FakeLamaPoll(Csv(Header));

        var responses = await lamaPoll.Client.GetResponsesAsync(SurveyId);

        await Assert.That(responses.Finished).IsEmpty();
        await Assert.That(responses.Unfinished).IsEmpty();
    }

    [Test]
    [Arguments("[]")]
    [Arguments("""[{"id":6,"name":"test-survey-old"}]""")]
    public async Task FailsIfNoSurveyHasExactlyTheConfiguredName(string polls)
    {
        using var lamaPoll = new FakeLamaPoll(polls);

        await Assert.That(await ErrorOf(lamaPoll)).IsEqualTo(SurveyProviderError.SurveyNotFound);
    }

    [Test]
    public async Task FailsIfSeveralSurveysHaveTheConfiguredName()
    {
        using var lamaPoll = new FakeLamaPoll("""[{"id":7,"name":"test-survey"},{"id":8,"name":"test-survey"}]""");

        await Assert.That(await ErrorOf(lamaPoll)).IsEqualTo(SurveyProviderError.SurveyNotUnique);
        await Assert.That(lamaPoll.Requests).HasSingleItem();
    }

    [Test]
    [Arguments(HttpStatusCode.Unauthorized, SurveyProviderError.AccessDenied)]
    [Arguments(HttpStatusCode.Forbidden, SurveyProviderError.AccessDenied)]
    [Arguments(HttpStatusCode.TooManyRequests, SurveyProviderError.Unavailable)]
    [Arguments(HttpStatusCode.InternalServerError, SurveyProviderError.Unavailable)]
    public async Task ReportsErrorAnswers(HttpStatusCode status, SurveyProviderError error)
    {
        using var lamaPoll = new FakeLamaPoll((status, "SYNTHETIC-ANSWER"));

        await Assert.That(await ErrorOf(lamaPoll)).IsEqualTo(error);
    }

    [Test]
    public async Task ReportsThatLamaPollIsNotReachable()
    {
        using var unreachable = new FakeLamaPoll(new HttpRequestException("Connection refused (test)."));
        using var timeout = new FakeLamaPoll(new TaskCanceledException("Timeout (test)."));

        await Assert.That(await ErrorOf(unreachable)).IsEqualTo(SurveyProviderError.Unavailable);
        await Assert.That(await ErrorOf(timeout)).IsEqualTo(SurveyProviderError.Unavailable);
    }

    [Test]
    public async Task ACancelledRequestIsNoSurveyProviderError()
    {
        using var lamaPoll = new FakeLamaPoll();
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.That(async () => await lamaPoll.Client.GetSurveyIdAsync(cancelled.Token))
            .Throws<OperationCanceledException>();
    }

    [Test]
    public async Task NamesMissingColumns()
    {
        using var lamaPoll = new FakeLamaPoll(Csv("vFINISHED;vATTR3;OTHER\n1;a;SYNTHETIC-ANSWER\n"));

        var exception = await ExceptionOf(() => lamaPoll.Client.GetResponsesAsync(SurveyId));

        await Assert.That(exception.Error).IsEqualTo(SurveyProviderError.UnexpectedData);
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
        using var lamaPoll = new FakeLamaPoll(results);

        var exception = await ExceptionOf(() => lamaPoll.Client.GetResponsesAsync(SurveyId));

        // NFR-22: exceptions are logged, so they must never contain answers.
        await Assert.That(exception.Error).IsEqualTo(SurveyProviderError.UnexpectedData);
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
    [Arguments("1;0;schule-a;7;a;SYNTHETIC;1;1\n", "an extra column in an unfinished response")]
    public async Task MalformedRowsAreAnErrorInsteadOfWrongCounts(string rows, string reason)
    {
        // Without the defect, the rows would have all columns.
        var csv = Csv(Header + rows.Replace("1\n", "1" + NoAnswers + "\n", StringComparison.Ordinal));
        using var lamaPoll = new FakeLamaPoll(csv);

        var exception = await ExceptionOf(() => lamaPoll.Client.GetResponsesAsync(SurveyId));

        await Assert.That(exception.Error).IsEqualTo(SurveyProviderError.UnexpectedData).Because(reason);
        await Assert.That(exception.ToString()).DoesNotContain("SYNTHETIC").Because(reason);
        await Assert.That(exception.ToString()).DoesNotContain("schule-a").Because(reason);
    }

    [Test]
    public async Task AMissingBullyingQuestionIsAnError()
    {
        using var lamaPoll = new FakeLamaPoll(Csv("vFINISHED;vATTR1;vATTR2;vATTR3;" + BullyingColumns.Replace(";V93", "", StringComparison.Ordinal) + "\n"));

        var exception = await ExceptionOf(() => lamaPoll.Client.GetResponsesAsync(SurveyId));

        await Assert.That(exception.Error).IsEqualTo(SurveyProviderError.UnexpectedData);
        await Assert.That(exception.Message).Contains("V93");
    }

    [Test]
    [Arguments("""{"message":"SYNTHETIC"}""")]
    [Arguments("""[{"type":"INPUT","question":{"de":"?"},"groups":null}]""")]
    public async Task AnUnexpectedQuestionCatalogIsAnError(string questions)
    {
        using var lamaPoll = new FakeLamaPoll(questions);

        var exception = await ExceptionOf(() => lamaPoll.Client.GetQuestionsAsync(SurveyId));

        await Assert.That(exception.Error).IsEqualTo(SurveyProviderError.UnexpectedData);
    }

    private static string UrlOf(FakeLamaPoll lamaPoll) => lamaPoll.Requests.Single().RequestUri!.AbsoluteUri;

    private static (string Finished, string School, string Grade, string Class) Class(SurveyResponse response) =>
        (response.Finished, response.School, response.Grade, response.Class);

    private static async Task<SurveyProviderError> ErrorOf(FakeLamaPoll lamaPoll) => (await ExceptionOf(() => lamaPoll.Client.GetSurveyIdAsync())).Error;

    private static async Task<SurveyProviderException> ExceptionOf(Func<Task> read)
    {
        try
        {
            await read();
        }
        catch (SurveyProviderException exception)
        {
            return exception;
        }

        throw new InvalidOperationException("The client reported no error.");
    }

    private static string Csv(string data) => JsonSerializer.Serialize(new { success = true, code = 200, data });
}
