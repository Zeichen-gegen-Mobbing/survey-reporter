using System.Text.Json.Nodes;
using SurveyReporter.OpenApi;

namespace SurveyReporter.Api.Tests.Integration;

/// <summary>
/// The committed OpenAPI description (src/SurveyReporter.Api/openapi.json), which the TypeScript client is
/// generated from, must be the one generated from the HTTP functions. See docs/decisions/0002-api-contract.md.
/// </summary>
public class OpenApiContractTests
{
    [Test]
    public async Task CommittedDocumentIsTheGeneratedDocument()
    {
        var generated = ApiDocument.Generate();

        var isUpToDate = JsonNode.DeepEquals(CommittedDocument(), generated);

        await Assert.That(isUpToDate).IsTrue()
            .Because("openapi.json is outdated. Run `pnpm generate:openapi` in the repository root "
                + "(or `dotnet run --project tools/SurveyReporter.OpenApi -- src/SurveyReporter.Api/openapi.json`)");
    }

    [Test]
    public async Task TheApiDocumentRequiresATokenExceptForHealth()
    {
        var paths = ApiDocument.Generate()["paths"]!;

        await Assert.That(paths["/classes"]!["get"]!["security"]).IsNotNull();
        await Assert.That(paths["/bullying-evaluation"]!["get"]!["security"]).IsNotNull();
        await Assert.That(paths["/report"]!["get"]!["security"]).IsNotNull();
        await Assert.That(paths["/health"]!["get"]!["security"]).IsNull();
    }

    private static JsonNode CommittedDocument() =>
        JsonNode.Parse(File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "SurveyReporter.Api", "openapi.json")))!;

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "SurveyReporter.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Repository root (SurveyReporter.slnx) not found.");
    }
}
