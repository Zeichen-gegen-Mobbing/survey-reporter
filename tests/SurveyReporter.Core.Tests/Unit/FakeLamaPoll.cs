using System.Net;
using System.Text;
using SurveyReporter.Core.LamaPoll;

namespace SurveyReporter.Core.Tests.Unit;

/// <summary>Gives the answers in order; a string is a 200 answer.</summary>
internal sealed class FakeLamaPoll : HttpMessageHandler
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
