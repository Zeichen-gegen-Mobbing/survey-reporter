using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SurveyReporter.OpenApi;

namespace SurveyReporter.Api.Tests;

/// <summary>
/// /api/health is anonymous (deploy smoke test, local readiness checks), so it must return no data.
/// </summary>
public class HealthFunctionTests
{
    [Test]
    public async Task ReturnsOkWithoutBody()
    {
        var result = HealthFunction.Run(new DefaultHttpContext().Request);

        await Assert.That(result).IsTypeOf<OkResult>();
    }

    [Test]
    public async Task IsDescribedWithoutResponseContent()
    {
        var operation = ApiDocument.Generate()["paths"]?["/health"]?["get"];

        await Assert.That(operation).IsNotNull();
        await Assert.That(operation!["operationId"]!.GetValue<string>()).IsEqualTo("getHealth");
        await Assert.That(operation["responses"]!["200"]!["content"]).IsNull();
    }
}
