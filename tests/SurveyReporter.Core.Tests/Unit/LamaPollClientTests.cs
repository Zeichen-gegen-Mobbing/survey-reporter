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

    [Test]
    public async Task ReadsTheExportOfTheConfiguredSurvey()
    {
        using var lamaPoll = new FakeLamaPoll(Polls, Csv($"{Header}1;1;schule-a;7;a;;2{NoAnswers}\n2;0;schule-b;8;;;3{NoAnswers}\n"));

        var responses = await lamaPoll.Client.GetResponsesAsync();

        await Assert.That(responses).IsEquivalentTo(
            [Unanswered("1", "schule-a", "7", "a"), Unanswered("0", "schule-b", "8", "")]);
        await Assert.That(lamaPoll.Requests.Select(request => request.RequestUri!.AbsoluteUri).ToList()).IsEquivalentTo(
        [
            "https://lamapoll.test/api/v2/polls?search=test-survey&limit=1000",
            "https://lamapoll.test/api/v2/polls/7/legacyResults?delimiter=%3B",
        ]);
    }

    [Test]
    public async Task SendsTheKeyAsBearerTokenOnly()
    {
        using var lamaPoll = new FakeLamaPoll(Polls, Csv(Header));

        await lamaPoll.Client.GetResponsesAsync();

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
        using var lamaPoll = new FakeLamaPoll(Polls, Csv(data.Replace("\n", lineEnd, StringComparison.Ordinal)));

        await Assert.That(await lamaPoll.Client.GetResponsesAsync()).IsEquivalentTo(
            [Unanswered("1", "schule;\"ä\"", "7", "a"), Unanswered("1", "schule-b", "8", "b")]);
    }

    [Test]
    public async Task ReadsAnExportAsWideAsTheRealOne()
    {
        // The real export has 145 columns; the values are synthetic.
        var names = string.Join(';', Enumerable.Range(1, 139).Select(number => $"V{number}").Append("V197").Append("V198"));
        var answers = string.Join(';', Enumerable.Repeat("2", 141));
        var rows = string.Concat(Enumerable.Repeat($"1;schule-a;7;a;{answers}\n", 1000));
        using var lamaPoll = new FakeLamaPoll(Polls, Csv($"vFINISHED;vATTR1;vATTR2;vATTR3;{names}\n{rows}"));

        await Assert.That((await lamaPoll.Client.GetResponsesAsync()).Count(response => response.IsFinished)).IsEqualTo(1000);
    }

    [Test]
    public async Task ASurveyWithoutResponsesGivesNoRows()
    {
        using var lamaPoll = new FakeLamaPoll(Polls, Csv(Header));

        await Assert.That(await lamaPoll.Client.GetResponsesAsync()).IsEmpty();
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

        await Assert.That(async () => await lamaPoll.Client.GetResponsesAsync(cancelled.Token))
            .Throws<OperationCanceledException>();
    }

    [Test]
    public async Task NamesMissingColumns()
    {
        using var lamaPoll = new FakeLamaPoll(Polls, Csv("vFINISHED;vATTR3;OTHER\n1;a;SYNTHETIC-ANSWER\n"));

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
        using var lamaPoll = new FakeLamaPoll(Polls, results);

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
        using var lamaPoll = new FakeLamaPoll(Polls, csv);

        var exception = await ExceptionOf(lamaPoll);

        await Assert.That(exception.Error).IsEqualTo(LamaPollError.UnexpectedData).Because(reason);
        await Assert.That(exception.ToString()).DoesNotContain("SYNTHETIC").Because(reason);
        await Assert.That(exception.ToString()).DoesNotContain("schule-a").Because(reason);
    }

    [Test]
    public async Task AMissingBullyingQuestionIsAnError()
    {
        using var lamaPoll = new FakeLamaPoll(Polls, Csv("vFINISHED;vATTR1;vATTR2;vATTR3;" + BullyingColumns.Replace(";V93", "", StringComparison.Ordinal) + "\n"));

        var exception = await ExceptionOf(lamaPoll);

        await Assert.That(exception.Error).IsEqualTo(LamaPollError.UnexpectedData);
        await Assert.That(exception.Message).Contains("V93");
    }

    private static SurveyResponse Unanswered(string finished, string school, string grade, string name) =>
        new(finished, school, grade, name, "", "", "", "", "", "", "", "", "", "", "", "");

    private static async Task<LamaPollError> ErrorOf(FakeLamaPoll lamaPoll) => (await ExceptionOf(lamaPoll)).Error;

    private static async Task<LamaPollException> ExceptionOf(FakeLamaPoll lamaPoll)
    {
        try
        {
            await lamaPoll.Client.GetResponsesAsync();
        }
        catch (LamaPollException exception)
        {
            return exception;
        }

        throw new InvalidOperationException("The client reported no error.");
    }

    private static string Csv(string data) => JsonSerializer.Serialize(new { success = true, code = 200, data });
}
