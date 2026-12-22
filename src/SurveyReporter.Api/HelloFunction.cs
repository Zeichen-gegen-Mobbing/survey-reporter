using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using SurveyReporter.Core;

namespace SurveyReporter.Api;

public static class HelloFunction
{
    // Anonymous for the skeleton only: it returns no data worth protecting.
    // Sign-in with the work account and access restriction (NFR-34) follow in issue #2.
    /// <summary>Hello World greeting from the core.</summary>
    [Function("Hello")]
    [ProducesResponseType<GreetingResponse>(StatusCodes.Status200OK)]
    public static IActionResult Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "hello")] HttpRequest request) =>
        new OkObjectResult(new GreetingResponse(HelloWorld.Greeting()));
}

public sealed record GreetingResponse(string Message);
