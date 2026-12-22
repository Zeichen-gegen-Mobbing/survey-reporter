using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SurveyReporter.OpenApi;

namespace SurveyReporter.Api.Tests;

/// <summary>
/// The committed and served OpenAPI description (openapi.json) must be the one generated from the HTTP functions.
/// See docs/decisions/0002-api-contract.md.
/// </summary>
public class OpenApiContractTests
{
    [Test]
    public async Task ServesOpenApiDocumentAsJson()
    {
        var result = OpenApiFunction.Run(new DefaultHttpContext().Request);

        var content = await Assert.That(result).IsTypeOf<ContentResult>();
        await Assert.That(content!.ContentType).IsEqualTo("application/json");
        await Assert.That(content.StatusCode).IsEqualTo(StatusCodes.Status200OK);
        await Assert.That(ServedDocument()["openapi"]!.GetValue<string>()).IsEqualTo("3.1.0");
    }

    [Test]
    public async Task ServedDocumentIsTheGeneratedDocument()
    {
        var generated = ApiDocument.Generate();

        var isUpToDate = JsonNode.DeepEquals(ServedDocument(), generated);

        await Assert.That(isUpToDate).IsTrue()
            .Because("openapi.json is outdated. Run `pnpm generate:openapi` in the repository root "
                + "(or `dotnet run --project tools/SurveyReporter.OpenApi -- src/SurveyReporter.Api/openapi.json`)");
    }

    [Test]
    public async Task ServedDocumentDescribesHello()
    {
        var operation = ServedDocument()["paths"]?["/hello"]?["get"];

        await Assert.That(operation).IsNotNull();
        await Assert.That(operation!["responses"]!["200"]!["content"]!["application/json"]!["schema"]!["$ref"]!.GetValue<string>())
            .IsEqualTo("#/components/schemas/GreetingResponse");
    }

    private static JsonNode ServedDocument()
    {
        var result = (ContentResult)OpenApiFunction.Run(new DefaultHttpContext().Request);
        return JsonNode.Parse(result.Content!)!;
    }
}
