using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using SurveyReporter.Core;

namespace SurveyReporter.Api;

public static class HelloFunction
{
    // Authentication is added later (NFR-34); the skeleton endpoint returns no data worth protecting.
    [Function("Hello")]
    public static IActionResult Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "hello")] HttpRequest request) =>
        new OkObjectResult(new GreetingResponse(HelloWorld.Greeting()));
}

public sealed record GreetingResponse(string Message);
