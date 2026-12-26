using System.Net;
using System.Text;
using System.Text.Json;

namespace SurveyReporter.Core.Tests.Unit;

/// <summary>The LamaPoll client against synthetic answers in the documented format; no network.</summary>
public class LamaPollClientTests
{
    private const string Polls = """[{"id":6,"name":"test-survey-old"},{"id":7,"name":"test-survey"}]""";

    [Test]
    public async Task ReadsTheExportOfTheConfiguredSurvey()
    {
        using var lamaPoll = new FakeLamaPoll(Polls, Csv("\"vFINISHED\";\"vATTR1\"\n\"1\";\"schule-a\"\n\"0\";\"schule-b\"\n"));

        var responses = await lamaPoll.Client.GetResponsesAsync(["vFINISHED", "vATTR1"]);

        await Assert.That(responses.Select(r => $"{r["vFINISHED"]} {r["vATTR1"]}").ToList()).IsEquivalentTo(["1 schule-a", "0 schule-b"]);
        await Assert.That(lamaPoll.Requests.Select(request => request.RequestUri!.AbsoluteUri).ToList()).IsEquivalentTo(
        [
            "https://lamapoll.test/api/v2/polls?search=test-survey&limit=1000",
            "https://lamapoll.test/api/v2/polls/7/legacyResults?delimiter=%3B",
        ]);
    }

    [Test]
    public async Task KeepsOnlyTheNeededColumnsOfTheFullExport()
    {
        // Free text with everything that CSV has to quote; the row after it must still be read correctly.
        const string freeText = "\"SYNTHETIC; \"\"free\"\" text\n1;schule-x;\"";
        using var lamaPoll = new FakeLamaPoll(
            Polls, Csv($"vID;V1;vFINISHED;V57;vATTR1;\n1;2;1;{freeText};schule-a;\n2;3;0;{freeText};schule-b;\n"));

        var responses = await lamaPoll.Client.GetResponsesAsync(["vFINISHED", "vATTR1"]);

        await Assert.That(responses.Select(r => string.Join(",", r.OrderBy(p => p.Key).Select(p => $"{p.Key}={p.Value}"))).ToList())
            .IsEquivalentTo(["vATTR1=schule-a,vFINISHED=1", "vATTR1=schule-b,vFINISHED=0"]);
    }

    [Test]
    public async Task CountsBullyingSituationsInAFullExport()
    {
        // Free text with everything that CSV has to quote, right before and after the needed columns.
        const string text = "\"SYNTHETIC; \"\"free\"\" text\n1;1;\"";
        string Rows(int count, string school, string answers) =>
            string.Concat(Enumerable.Repeat($"9;1;1;1;{school};7;a;;{text};{answers};{text};3;\n", count));
        var csv = "vID;vANONYM;vCOMPLETED;vFINISHED;vATTR1;vATTR2;vATTR3;vATTR4;V159;V14;V15;V178;V197;V17;V18;V19;V20;V21;V42;V93;V32;V198;V102;V140;V57;\n"
            // More than one person, so the question about the one person was skipped, with each possible code for that.
            + Rows(1, "schule-a", "1;2;1;2;;;;;;;1;1;1;2")
            + Rows(1, "schule-a", "1;3;1;2;-1;-1;-1;-1;-1;-1;2;1;-1;2")
            + Rows(1, "schule-a", "1;3;1;2;-2;-2;-2;-2;-2;-2;2;1;1;-2")
            // One person who is older.
            + Rows(1, "schule-a", "1;2;1;1;0;1;0;0;0;0;1;1;2;2")
            // One person with none of the characteristics, so only four criteria are met.
            + Rows(1, "schule-a", "1;2;1;1;0;0;0;0;0;1;1;1;1;1")
            // Not affected: everything skipped.
            + Rows(1, "schule-a", ";;;;;;;;;;;;;")
            + Rows(1, "schule-a", "-1;-1;-1;-1;-1;-1;-1;-1;-1;-1;-1;-1;-1;-1")
            + Rows(1, "schule-a", "-2;-2;-2;-2;-2;-2;-2;-2;-2;-2;-2;-2;-2;-2")
            + Rows(4, "schule-b", "1;2;1;2;;;;;;;1;1;1;2");
        using var lamaPoll = new FakeLamaPoll(Polls, Csv(csv));

        var classes = FinishedResponses.CountByClass(
            await lamaPoll.Client.GetResponsesAsync(FinishedResponses.Columns, BullyingCriteria.Variables));

        await Assert.That(classes).IsEquivalentTo(
        [
            new ClassResponses("schule-a", "7", "a", 8, new BullyingCount(4, 5, 5, 4, 5, 5)),
            new ClassResponses("schule-b", "7", "a", 4, new BullyingCount(4, 4, 4, 4, 4, 4)),
        ]);
    }

    [Test]
    public async Task SendsTheKeyAsBearerTokenOnly()
    {
        using var lamaPoll = new FakeLamaPoll(Polls, Csv("vFINISHED\n1\n"));

        await lamaPoll.Client.GetResponsesAsync(["vFINISHED"]);

        foreach (var request in lamaPoll.Requests)
        {
            await Assert.That(request.Headers.Authorization?.ToString()).IsEqualTo("Bearer [API_KEY]");
            await Assert.That(request.RequestUri!.AbsoluteUri).DoesNotContain("API_KEY");
        }
    }

    [Test]
    public async Task KeepsEmptyValuesAsEmptyStrings()
    {
        using var lamaPoll = new FakeLamaPoll(Polls, Csv("\"vATTR1\";\"vATTR2\";\n\"schule-a\";\"\";\n"));

        var response = (await lamaPoll.Client.GetResponsesAsync(["vATTR1", "vATTR2"])).Single();

        await Assert.That(response["vATTR2"]).IsEqualTo("");
    }

    [Test]
    public async Task ReadsQuotedValues()
    {
        using var lamaPoll = new FakeLamaPoll(Polls, Csv("vATTR1;vATTR2\r\n\"a;\"\"b\"\"\nä\";2\r\n"));

        var response = (await lamaPoll.Client.GetResponsesAsync(["vATTR1", "vATTR2"])).Single();

        await Assert.That(response["vATTR1"]).IsEqualTo("a;\"b\"\nä");
        await Assert.That(response["vATTR2"]).IsEqualTo("2");
    }

    [Test]
    public async Task ASurveyWithoutResponsesGivesNoRows()
    {
        using var lamaPoll = new FakeLamaPoll(Polls, Csv("vFINISHED\n"));

        await Assert.That(await lamaPoll.Client.GetResponsesAsync(["vFINISHED"])).IsEmpty();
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

        await Assert.That(async () => await lamaPoll.Client.GetResponsesAsync(["vFINISHED"], cancellationToken: cancelled.Token))
            .Throws<OperationCanceledException>();
    }

    [Test]
    public async Task NamesMissingColumns()
    {
        using var lamaPoll = new FakeLamaPoll(Polls, Csv("vFINISHED;OTHER\n1;SYNTHETIC-ANSWER\n"));

        var exception = await ExceptionOf(lamaPoll, "vFINISHED", "vATTR1", "vATTR2");

        await Assert.That(exception.Error).IsEqualTo(LamaPollError.UnexpectedData);
        await Assert.That(exception.Message).Contains("vATTR1, vATTR2");
    }

    [Test]
    public async Task LeavesOutOptionalColumnsThatDoNotExist()
    {
        using var lamaPoll = new FakeLamaPoll(Polls, Csv("vFINISHED;V14;OTHER\n1;2;SYNTHETIC-ANSWER\n"));

        var response = (await lamaPoll.Client.GetResponsesAsync(["vFINISHED"], ["V14", "V15"])).Single();

        await Assert.That(response.Select(p => $"{p.Key}={p.Value}").ToList()).IsEquivalentTo(["vFINISHED=1", "V14=2"]);
    }

    [Test]
    [Arguments("""SYNTHETIC-ANSWER""")]
    [Arguments("""{"success":true}""")]
    [Arguments("""{"data":""}""")]
    [Arguments("""{"data":"\n"}""")]
    [Arguments("""{"data":{"SYNTHETIC-ANSWER":1}}""")]
    [Arguments("""{"data":"vATTR1;vFINISHED\nSYNTHETIC-ANSWER\n"}""")]
    [Arguments("""{"data":"vFINISHED;vATTR1\n1;\"SYNTHETIC-ANSWER\n"}""")]
    [Arguments("""{"data":"vFINISHED;V57\n1;SYNTHETIC-ANSWER\n"}""")]
    public async Task UnexpectedDataIsAnErrorWithoutAnyAnswer(string results)
    {
        using var lamaPoll = new FakeLamaPoll(Polls, results);

        var exception = await ExceptionOf(lamaPoll, "vFINISHED", "vATTR1");

        // NFR-22: exceptions are logged, so they must never contain answers.
        await Assert.That(exception.Error).IsEqualTo(LamaPollError.UnexpectedData);
        await Assert.That(exception.ToString()).DoesNotContain("SYNTHETIC-ANSWER");
    }

    [Test]
    [Arguments("1;1;schule-a;7;a;SYNTHETIC\nSYNTHETIC;1;t;8;b;1\n", "an unquoted line break")]
    [Arguments("1;1;schule-a;7;a;SYNTHETIC\"x;1\n2;1;schule-a;7;a;SYNTHETIC\"x;1\n3;1;schule-a;7;a;;1\n", "stray quotes in unquoted text")]
    [Arguments("1;1;schule-a;7;a;\"SYNTHETIC\"x;1\n", "text after a closing quote")]
    [Arguments("1;SYNTHETIC;1;schule-a;7;a;t;1\n", "an unquoted delimiter before the needed columns")]
    [Arguments("1;1;schule-a;7;a;SYNTHETIC;1;1\n", "an extra column")]
    [Arguments("1;1;SYNTHETIC;7;a\n", "a row cut off after the class")]
    [Arguments("1;1;SYNTHETIC\rx;7;a;t;1\n", "a carriage return within an unquoted value")]
    [Arguments("1;1;\"\"\r\"SYNTHETIC\";7;a;t;1\n", "a carriage return between two quoted values")]
    public async Task MalformedRowsAreAnErrorInsteadOfWrongCounts(string rows, string reason)
    {
        using var lamaPoll = new FakeLamaPoll(Polls, Csv("vID;vFINISHED;vATTR1;vATTR2;vATTR3;V57;V1\n" + rows));

        var exception = await ExceptionOf(lamaPoll, [.. FinishedResponses.Columns]);

        await Assert.That(exception.Error).IsEqualTo(LamaPollError.UnexpectedData).Because(reason);
        await Assert.That(exception.ToString()).DoesNotContain("SYNTHETIC").Because(reason);
        await Assert.That(exception.ToString()).DoesNotContain("schule-a").Because(reason);
    }

    [Test]
    public async Task LinesThatEndWithACarriageReturnOnlyAreAnErrorInsteadOfNoResponses()
    {
        using var lamaPoll = new FakeLamaPoll(Polls, Csv("vFINISHED;vATTR1;V1\r1;SYNTHETIC;1\r"));

        var exception = await ExceptionOf(lamaPoll, "vFINISHED", "vATTR1");

        await Assert.That(exception.Error).IsEqualTo(LamaPollError.UnexpectedData);
        await Assert.That(exception.ToString()).DoesNotContain("SYNTHETIC");
    }

    private static async Task<LamaPollError> ErrorOf(FakeLamaPoll lamaPoll) => (await ExceptionOf(lamaPoll, "vFINISHED")).Error;

    private static async Task<LamaPollException> ExceptionOf(FakeLamaPoll lamaPoll, params string[] columns)
    {
        try
        {
            await lamaPoll.Client.GetResponsesAsync(columns);
        }
        catch (LamaPollException exception)
        {
            return exception;
        }

        throw new InvalidOperationException("The client reported no error.");
    }

    private static string Csv(string data) => JsonSerializer.Serialize(new { success = true, code = 200, data });

    /// <summary>Gives the answers in order; a string is a 200 answer.</summary>
    private sealed class FakeLamaPoll : HttpMessageHandler
    {
        private readonly Queue<Func<HttpResponseMessage>> _answers;
        private readonly HttpClient _http;

        public FakeLamaPoll(params string[] answers)
            : this(answers.Select(answer => Answer(HttpStatusCode.OK, answer)))
        {
        }

        public FakeLamaPoll((HttpStatusCode Status, string Body) answer)
            : this([Answer(answer.Status, answer.Body)])
        {
        }

        public FakeLamaPoll(Exception exception)
            : this([() => throw exception])
        {
        }

        private FakeLamaPoll(IEnumerable<Func<HttpResponseMessage>> answers)
        {
            _answers = new(answers);
            _http = new HttpClient(this, disposeHandler: false);
            Client = new LamaPollClient(
                _http,
                new LamaPollOptions { ApiKey = "[API_KEY]", BaseUrl = "https://lamapoll.test/api/v2", SurveyName = "test-survey" });
        }

        public LamaPollClient Client { get; }

        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests.Add(request);
            return Task.FromResult(_answers.Dequeue()());
        }

        protected override void Dispose(bool disposing)
        {
            _http.Dispose();
            base.Dispose(disposing);
        }

        private static Func<HttpResponseMessage> Answer(HttpStatusCode status, string body) =>
            () => new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
    }
}
