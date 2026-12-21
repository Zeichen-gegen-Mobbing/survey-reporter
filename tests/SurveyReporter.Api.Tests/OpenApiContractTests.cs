using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace SurveyReporter.Api.Tests;

/// <summary>
/// Checks that the HTTP functions and the OpenAPI description (openapi.json) don't drift apart.
/// See docs/decisions/0002-api-contract.md.
/// </summary>
public class OpenApiContractTests
{
    private static readonly Assembly _api = typeof(HelloFunction).Assembly;

    [Test]
    public async Task ServesOpenApiDocumentAsJson()
    {
        var result = OpenApiFunction.Run(new DefaultHttpContext().Request);

        var content = await Assert.That(result).IsTypeOf<ContentResult>();
        await Assert.That(content!.ContentType).IsEqualTo("application/json");
        await Assert.That(content.StatusCode).IsEqualTo(StatusCodes.Status200OK);
        await Assert.That(LoadDocument()["openapi"]!.GetValue<string>()).StartsWith("3.1");
    }

    [Test]
    public async Task DescribedOperationsMatchHttpFunctions()
    {
        var implemented = HttpFunctionOperations().Order().ToList();

        var described = DescribedOperations().Order().ToList();

        await Assert.That(described).IsEquivalentTo(implemented);
    }

    [Test]
    public async Task SchemasMatchResponseTypes()
    {
        var schemas = LoadDocument()["components"]!["schemas"]!.AsObject();

        await Assert.That(schemas.Count).IsGreaterThan(0);
        foreach (var (name, schema) in schemas)
        {
            var type = _api.GetTypes().SingleOrDefault(t => t.Name == name);
            await Assert.That(type).IsNotNull().Because($"schema '{name}' needs a C# type with the same name");

            var typeProperties = type!
                .GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Select(p => JsonNamingPolicy.CamelCase.ConvertName(p.Name))
                .Order()
                .ToList();
            var schemaProperties = schema!["properties"]!.AsObject().Select(p => p.Key).Order().ToList();

            await Assert.That(schemaProperties).IsEquivalentTo(typeProperties).Because($"schema '{name}'");
        }
    }

    private static JsonNode LoadDocument()
    {
        var result = (ContentResult)OpenApiFunction.Run(new DefaultHttpContext().Request);
        return JsonNode.Parse(result.Content!)!;
    }

    private static IEnumerable<string> DescribedOperations()
    {
        var paths = LoadDocument()["paths"]!.AsObject();
        return paths.SelectMany(path => path.Value!.AsObject().Select(method => $"{method.Key.ToUpperInvariant()} {path.Key}"));
    }

    private static IEnumerable<string> HttpFunctionOperations()
    {
        return
            from type in _api.GetTypes()
            from method in type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance)
            let function = method.GetCustomAttribute<FunctionAttribute>()
            where function is not null && function.Name != OpenApiFunction.Name
            from parameter in method.GetParameters()
            let trigger = parameter.GetCustomAttribute<HttpTriggerAttribute>()
            where trigger is not null
            from httpMethod in trigger.Methods ?? []
            select $"{httpMethod.ToUpperInvariant()} /{trigger.Route}";
    }
}
