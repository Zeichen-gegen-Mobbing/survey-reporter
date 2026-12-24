using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SurveyReporter.Api.Functions;
using SurveyReporter.OpenApi;

namespace SurveyReporter.Api.Tests;

/// <summary>
/// /api/access lets the frontend check after sign-in whether the user may use the app.
/// The authentication middleware rejects every other caller before the function runs.
/// </summary>
public class AccessFunctionTests
{
    [Test]
    public async Task ReturnsNoContent()
    {
        var result = AccessFunction.Run(new DefaultHttpContext().Request);

        await Assert.That(result).IsTypeOf<NoContentResult>();
    }

    [Test]
    public async Task IsDescribedWithItsAuthorizationResponses()
    {
        var responses = ApiDocument.Generate()["paths"]?["/access"]?["get"]?["responses"];

        await Assert.That(responses).IsNotNull();
        await Assert.That(responses!.AsObject().Select(response => response.Key))
            .IsEquivalentTo(["204", "401", "403"]);
    }
}
