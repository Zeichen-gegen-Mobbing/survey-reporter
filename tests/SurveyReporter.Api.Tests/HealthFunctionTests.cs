using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SurveyReporter.OpenApi;

namespace SurveyReporter.Api.Tests;

/// <summary>
/// /api/health is anonymous (deploy smoke test, local readiness checks). It reports only whether the
/// LamaPoll API key is set and must never return the key or anything derived from it (NFR-31/32).
/// </summary>
public class HealthFunctionTests
{
    // Synthetic value, never a real key.
    private const string SyntheticKey = "SYNTHETIC-LAMAPOLL-KEY-0123456789";

    [Test]
    public async Task ReturnsOkWhenTheApiKeyIsSet()
    {
        var response = await Invoke(SyntheticKey);

        await Assert.That(response.StatusCode).IsEqualTo(StatusCodes.Status200OK);
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("   ")]
    public async Task Returns500WhenTheApiKeyIsMissingOrEmpty(string? apiKey)
    {
        var response = await Invoke(apiKey);

        await Assert.That(response.StatusCode).IsEqualTo(StatusCodes.Status500InternalServerError);
    }

    [Test]
    public async Task Returns500WhenTheKeyVaultReferenceIsNotResolved()
    {
        // App Service keeps the reference string as the value if it can't resolve the reference.
        var response = await Invoke("@Microsoft.KeyVault(VaultName=[VAULT];SecretName=[SECRET])");

        await Assert.That(response.StatusCode).IsEqualTo(StatusCodes.Status500InternalServerError);
    }

    [Test]
    public async Task NeverReturnsTheKeyOrABody()
    {
        var response = await Invoke(SyntheticKey);

        await Assert.That(response.Body).IsEmpty();
        foreach (var header in response.Headers)
        {
            await Assert.That(header.Value.ToString()).DoesNotContain("SYNTHETIC").Because(header.Key);
        }
    }

    [Test]
    public async Task IsDescribedWithoutResponseContent()
    {
        var operation = ApiDocument.Generate()["paths"]?["/health"]?["get"];

        await Assert.That(operation).IsNotNull();
        await Assert.That(operation!["operationId"]!.GetValue<string>()).IsEqualTo("getHealth");
        await Assert.That(operation["responses"]!["200"]!["content"]).IsNull();
        await Assert.That(operation["responses"]!["500"]).IsNotNull();
        await Assert.That(operation["responses"]!["500"]!["content"]).IsNull();
    }

    private static async Task<(int StatusCode, string Body, IHeaderDictionary Headers)> Invoke(string? apiKey)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["LamaPoll:ApiKey"] = apiKey })
            .Build();
        using var services = new ServiceCollection().AddLogging().AddMvcCore().Services.BuildServiceProvider();
        using var body = new MemoryStream();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Response.Body = body;

        var result = new HealthFunction(configuration).Run(context.Request);
        await result.ExecuteResultAsync(new ActionContext { HttpContext = context });

        return (context.Response.StatusCode, Encoding.UTF8.GetString(body.ToArray()), context.Response.Headers);
    }
}
