using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace SurveyReporter.Api;

/// <summary>
/// Serves the OpenAPI description (openapi.json), the contract the frontend client is generated from.
/// See docs/decisions/0002-api-contract.md.
/// </summary>
public static class OpenApiFunction
{
    public const string Name = "OpenApi";

    private static readonly Lazy<string> _document = new(LoadDocument);

    // Anonymous for the skeleton only. Sign-in with the work account (NFR-34) follows in issue #2.
    // Not part of the described API itself.
    [Function(Name)]
    [ApiExplorerSettings(IgnoreApi = true)]
    public static IActionResult Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "openapi.json")] HttpRequest request) =>
        new ContentResult
        {
            Content = _document.Value,
            ContentType = "application/json",
            StatusCode = StatusCodes.Status200OK,
        };

    private static string LoadDocument()
    {
        using var stream = typeof(OpenApiFunction).Assembly.GetManifestResourceStream("SurveyReporter.Api.openapi.json")
            ?? throw new InvalidOperationException("Embedded resource openapi.json not found.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
