using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SurveyReporter.Api.Functions;
using SurveyReporter.Core;

namespace SurveyReporter.Api.Tests.Integration;

/// <summary>GET /api/classes and the answers of a class with the services of AddLamaPoll, the middlewares and synthetic LamaPoll answers; no network.</summary>
public class ClassesFunctionTests
{
    private const string Survey = """[{"id":7,"name":"test-survey"}]""";
    private const string NoQuestions = "[]";
    private const string BullyingColumns = "V14;V15;V197;V17;V18;V19;V20;V21;V42;V93;V198;V102";
    private const string NoAnswers = ";;;;;;;;;;;;";
    private const string Columns = "vFINISHED;vATTR1;vATTR2;vATTR3;" + BullyingColumns;

    [Test]
    public async Task ReturnsTheClassesWithTheirFinishedResponses()
    {
        var response = await Invoke(Survey, NoQuestions, Results($"{Columns}\n1;schule-a;7;a{NoAnswers}\n0;schule-a;7;a{NoAnswers}\n"));

        await Assert.That(response.StatusCode).IsEqualTo(StatusCodes.Status200OK);
        await Assert.That(JsonNode.DeepEquals(
            JsonNode.Parse(response.Body),
            JsonNode.Parse("""[{"school":"schule-a","grade":"7","class":"a","finishedResponses":1}]"""))).IsTrue().Because(response.Body);
    }

    [Test]
    public async Task ForbidsStoringTheAnswer()
    {
        // NFR-21: not even in the browser's cache.
        var response = await Invoke(Survey, NoQuestions, Results(Columns + "\n"));

        await Assert.That(response.Headers.CacheControl.ToString()).IsEqualTo("no-store");
    }

    [Test]
    public async Task TellsWhyLamaPollFailed()
    {
        var response = await Invoke("[]");

        await Assert.That(response.StatusCode).IsEqualTo(StatusCodes.Status500InternalServerError);
        await Assert.That(response.Headers.ContentType.ToString()).StartsWith("application/problem+json");
        var problem = JsonNode.Parse(response.Body)!;
        await Assert.That((int?)problem["status"]).IsEqualTo(StatusCodes.Status500InternalServerError);
        await Assert.That((string?)problem["error"]).IsEqualTo("SurveyNotFound");
    }

    [Test]
    public async Task NeverLogsOrReturnsAnswersOrTheKey()
    {
        // Synthetic answer codes and free text with everything CSV has to quote.
        const string answers = "SYNTHETIC-CODE;\"SYNTHETIC-TEXT; \"\"quoted\"\"\nSYNTHETIC-LINE;1\"";
        var successful = await Invoke(Survey, NoQuestions, Results($"vID;vFINISHED;vATTR1;vATTR2;vATTR3;V1;V57;{BullyingColumns}\n1;1;schule-a;7;a;{answers}{NoAnswers}\n"));
        var missingColumn = await Invoke(Survey, NoQuestions, Results($"vID;vFINISHED;vATTR1;vATTR2;V1;V57;{BullyingColumns}\n1;1;schule-a;7;{answers}{NoAnswers}\n"));
        var brokenRow = await Invoke(Survey, NoQuestions, Results($"V1;V57;vFINISHED;vATTR1;vATTR2;vATTR3;{BullyingColumns}\n{answers}\n"));

        await Assert.That(successful.StatusCode).IsEqualTo(StatusCodes.Status200OK);
        foreach (var response in new[] { successful, missingColumn, brokenRow })
        {
            await Assert.That(response.Body).DoesNotContain("SYNTHETIC");
            var logs = string.Join("\n", response.Logs);
            await Assert.That(logs).DoesNotContain("SYNTHETIC");
            await Assert.That(logs).DoesNotContain("schule-a");
        }

        await Assert.That(missingColumn.Body).Contains("UnexpectedData");
        await Assert.That(brokenRow.Body).Contains("UnexpectedData");
    }

    [Test]
    public async Task ReturnsTheAnswersOfTheRequestedClass()
    {
        var response = await InvokeAnswers(
            new SchoolClass("schule-a", "7", "a"),
            Survey,
            NoQuestions,
            Results(
                Columns + "\n"
                + "1;schule-a;7;a;1;1;1;;1;;;;;5;;2\n1;schule-a;7;b;1;;;;;;;;;;;\n"));

        await Assert.That(response.StatusCode).IsEqualTo(StatusCodes.Status200OK);
        await Assert.That(response.Headers.CacheControl.ToString()).IsEqualTo("no-store");
        await Assert.That(JsonNode.DeepEquals(
            JsonNode.Parse(response.Body),
            JsonNode.Parse("""
                {
                  "finishedResponses": 1,
                  "situations": 0,
                  "participants": [{
                    "metCriteria": ["Frequency", "PowerImbalance", "Helplessness"],
                    "answers": {
                      "frequency": "AtLeastOnceAWeek", "duration": "LessThanOneMonth", "persons": "One",
                      "characteristics": ["Older"], "feeling": "Fun", "feelsHelpless": null, "canStopItAlone": false
                    }
                  }]
                }
                """))).IsTrue().Because(response.Body);
    }

    [Test]
    [Arguments(9, "PercentagesOnly", false)]
    [Arguments(10, "Full", true)]
    public async Task ReturnsTheReportWithFreeTextOnlyIfItIsAnonymous(int responses, string content, bool hasFreeText)
    {
        const string questions = """
            [{"pagePosition":1,"position":1,"question":{"de":"Text?"},"type":"INPUT",
              "groups":[{"inputType":"MULTILINE","varnames":["V57"],"codes":[""],"labels":[],"items":[]}]}]
            """;
        var rows = string.Concat(Enumerable.Repeat($"1;schule-a;7;a{NoAnswers};SYNTHETIC-TEXT\n", responses));

        var response = await InvokeReport(Survey, questions, Results($"{Columns};V57\n{rows}"));

        await Assert.That(response.StatusCode).IsEqualTo(StatusCodes.Status200OK);
        await Assert.That(response.Headers.CacheControl.ToString()).IsEqualTo("no-store");
        await Assert.That((string?)JsonNode.Parse(response.Body)!["content"]).IsEqualTo(content);
        await Assert.That(response.Body.Contains("SYNTHETIC-TEXT", StringComparison.Ordinal)).IsEqualTo(hasFreeText);
        await Assert.That(string.Join("\n", response.Logs)).DoesNotContain("SYNTHETIC").And.DoesNotContain("schule-a");
    }

    private static string Results(string data) => JsonSerializer.Serialize(new { success = true, data });

    private static async Task<(int StatusCode, string Body, IHeaderDictionary Headers, List<string> Logs)> Invoke(params string[] answers) =>
        await Invoke<ClassesFunction>((function, request) => function.Run(request), answers);

    private static async Task<(int StatusCode, string Body, IHeaderDictionary Headers, List<string> Logs)> InvokeAnswers(
        SchoolClass query, params string[] answers) =>
        await Invoke<BullyingEvaluationFunction>((function, request) => function.Run(request, query), answers);

    private static async Task<(int StatusCode, string Body, IHeaderDictionary Headers, List<string> Logs)> InvokeReport(
        params string[] answers) =>
        await Invoke<ReportFunction>((function, request) => function.Run(request, new SchoolClass("schule-a", "7", "a")), answers);

    private static async Task<(int StatusCode, string Body, IHeaderDictionary Headers, List<string> Logs)> Invoke<TFunction>(
        Func<TFunction, HttpRequest, Task<IActionResult>> run, string[] answers)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["LamaPoll:ApiKey"] = "SYNTHETIC-KEY",
                ["LamaPoll:BaseUrl"] = "https://lamapoll.test/api/v2",
                ["LamaPoll:SurveyName"] = "test-survey",
            })
            .Build();
        var logs = new CapturingLoggerProvider();
        var services = new ServiceCollection()
            .AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(logs))
            .AddLamaPoll(configuration);
        services.AddMvcCore();
        using var handler = new AnswersInOrder(answers);
        services.ConfigureHttpClientDefaults(client => client.ConfigurePrimaryHttpMessageHandler(() => handler));

        await using var provider = services.BuildServiceProvider();
        using var body = new MemoryStream();
        var context = new DefaultHttpContext { RequestServices = provider };
        context.Response.Body = body;

        async Task RunFunction(FunctionContext functionContext)
        {
            var result = await run(ActivatorUtilities.CreateInstance<TFunction>(provider), context.Request);
            await result.ExecuteResultAsync(new ActionContext { HttpContext = context });
        }

        var problems = ActivatorUtilities.CreateInstance<LamaPollProblemMiddleware>(provider);
        await new NoStoreMiddleware().Invoke(
            new HttpFunctionContext(context), functionContext => problems.Invoke(functionContext, RunFunction));

        return (context.Response.StatusCode, Encoding.UTF8.GetString(body.ToArray()), context.Response.Headers, logs.Messages);
    }

    private sealed class HttpFunctionContext(HttpContext httpContext) : FunctionContext
    {
        // GetHttpContext() of the ASP.NET Core integration reads this key.
        public override IDictionary<object, object> Items { get; set; } = new Dictionary<object, object> { ["HttpRequestContext"] = httpContext };

        public override IServiceProvider InstanceServices { get; set; } = httpContext.RequestServices;

        public override string InvocationId => throw new NotSupportedException();

        public override string FunctionId => throw new NotSupportedException();

        public override TraceContext TraceContext => throw new NotSupportedException();

        public override BindingContext BindingContext => throw new NotSupportedException();

        public override RetryContext RetryContext => throw new NotSupportedException();

        public override FunctionDefinition FunctionDefinition => throw new NotSupportedException();

        public override IInvocationFeatures Features => throw new NotSupportedException();
    }

    private sealed class AnswersInOrder(IEnumerable<string> answers) : HttpMessageHandler
    {
        private readonly Queue<string> _answers = new(answers);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(_answers.Dequeue(), Encoding.UTF8, "application/json"),
            });
    }

    private sealed class CapturingLoggerProvider : ILoggerProvider, ILogger
    {
        public List<string> Messages { get; } = [];

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Messages.Add($"{formatter(state, exception)} {exception}");

        public void Dispose()
        {
        }
    }
}
