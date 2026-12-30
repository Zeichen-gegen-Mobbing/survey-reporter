using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using SurveyReporter.OpenApi;

namespace SurveyReporter.Api.Tests.Unit;

public class OpenApiDocumentGeneratorTests
{
    private const string ItemPath = "/items/{id}/{label}";

    [Test]
    public async Task DescribesOpenApiVersionInfoAndServer()
    {
        var document = Generate(typeof(SampleFunctions));

        await Assert.That(document["openapi"]!.GetValue<string>()).IsEqualTo("3.1.0");
        await Assert.That(document["info"]!["title"]!.GetValue<string>()).IsEqualTo("Test API");
        await Assert.That(document["info"]!["version"]!.GetValue<string>()).IsEqualTo("1.2.3");
        await Assert.That(document["servers"]![0]!["url"]!.GetValue<string>()).IsEqualTo("/api");
    }

    [Test]
    public async Task DescribesRouteWithoutConstraintsAndOptionalMarkers()
    {
        var paths = Paths(Generate(typeof(SampleFunctions)));

        await Assert.That(paths).IsEquivalentTo([ItemPath]);
    }

    [Test]
    public async Task DescribesOperation()
    {
        var operation = Generate(typeof(SampleFunctions))["paths"]![ItemPath]!["get"]!;

        await Assert.That(operation["operationId"]!.GetValue<string>()).IsEqualTo("getItem");
        await Assert.That(operation["summary"]!.GetValue<string>()).IsEqualTo("Gets an item.");
        var parameters = operation["parameters"]!.AsArray()
            .Select(parameter => $"{parameter!["in"]}:{parameter["name"]}:{parameter["required"]}")
            .ToList();
        await Assert.That(parameters).IsEquivalentTo(["path:id:true", "path:label:true"]);
        await Assert.That(operation["parameters"]![0]!["schema"]!.ToJsonString())
            .IsEqualTo("""{"type":"integer","format":"int32"}""");
    }

    [Test]
    public async Task DescribesATypeThatOccursAgainWithoutReferences()
    {
        var schema = Generate(typeof(RepeatedTypeFunction))["components"]!["schemas"]!["SampleParent"]!;

        await Assert.That(schema["properties"]!["second"]!["items"]!["properties"]!["name"]).IsNotNull();
        await Assert.That(schema.ToJsonString()).DoesNotContain("$ref");
    }

    [Test]
    public async Task TypesPathParametersByRouteConstraint()
    {
        var operation = Generate(typeof(TypedRouteFunction))["paths"]!["/typed/{a}/{b}/{c}/{d}/{e}"]!["get"]!;

        var schemas = operation["parameters"]!.AsArray()
            .ToDictionary(parameter => parameter!["name"]!.GetValue<string>(), parameter => parameter!["schema"]!);

        await Assert.That(schemas["a"].ToJsonString()).IsEqualTo("""{"type":"integer","format":"int32"}""");
        await Assert.That(schemas["b"].ToJsonString()).IsEqualTo("""{"type":"integer","format":"int64"}""");
        await Assert.That(schemas["c"].ToJsonString()).IsEqualTo("""{"type":"boolean"}""");
        await Assert.That(schemas["d"].ToJsonString()).IsEqualTo("""{"type":"string","format":"uuid"}""");
        await Assert.That(schemas["e"].ToJsonString()).IsEqualTo("""{"type":"string"}""");
    }

    [Test]
    public async Task DescribesThePropertiesOfTheQueryObjectAsQueryParameters()
    {
        var operation = Generate(typeof(QueryFunction))["paths"]!["/query"]!["get"]!;

        await Assert.That(operation["parameters"]!.ToJsonString()).IsEqualTo(
            """[{"name":"first","in":"query","required":true,"schema":{"type":"string"}},{"name":"second","in":"query","required":false,"schema":{"type":"string","default":""}}]""");
    }

    [Test]
    public async Task DescribesResponsesWithSchemaReferences()
    {
        var responses = Generate(typeof(SampleFunctions))["paths"]![ItemPath]!["get"]!["responses"]!;

        await Assert.That(responses["200"]!["description"]!.GetValue<string>()).IsEqualTo("OK");
        await Assert.That(responses["200"]!["content"]!["application/json"]!["schema"]!["$ref"]!.GetValue<string>())
            .IsEqualTo("#/components/schemas/SampleItem");
        await Assert.That(responses["404"]!["description"]!.GetValue<string>()).IsEqualTo("Not Found");
        await Assert.That(responses["404"]!["content"]).IsNull();
    }

    [Test]
    public async Task DescribesProblemDetailsWithTheirMediaType()
    {
        var content = Generate(typeof(ProblemFunction))["paths"]!["/problem"]!["get"]!["responses"]!["502"]!["content"]!;

        await Assert.That(content.AsObject().Select(mediaType => mediaType.Key).ToList()).IsEquivalentTo(["application/problem+json"]);
        await Assert.That(content["application/problem+json"]!["schema"]!["$ref"]!.GetValue<string>())
            .IsEqualTo("#/components/schemas/SampleProblem");
    }

    [Test]
    public async Task DescribesListsAsArraysOfTheirItemSchema()
    {
        var document = Generate(typeof(ListFunction));

        await Assert.That(document["paths"]!["/list"]!["get"]!["responses"]!["200"]!["content"]!["application/json"]!["schema"]!.ToJsonString())
            .IsEqualTo("""{"type":"array","items":{"$ref":"#/components/schemas/SampleItem"}}""");
        await Assert.That(document["components"]!["schemas"]!.AsObject().Select(schema => schema.Key).ToList()).IsEquivalentTo(["SampleItem"]);
    }

    [Test]
    public async Task SchemasMatchTheJsonSerializerContract()
    {
        var schema = Generate(typeof(SampleFunctions))["components"]!["schemas"]!["SampleItem"]!;

        var expected = new JsonSerializerOptions(JsonSerializerOptions.Web) { NumberHandling = JsonNumberHandling.Strict }.GetJsonSchemaAsNode(
            typeof(SampleFunctions.SampleItem),
            new JsonSchemaExporterOptions { TreatNullObliviousAsNonNullable = true });

        await Assert.That(JsonNode.DeepEquals(schema, expected)).IsTrue().Because(schema.ToJsonString());
        await Assert.That(schema["required"]!.AsArray().Select(name => name!.GetValue<string>()).ToList())
            .IsEquivalentTo(["id", "name", "note"]);
    }

    [Test]
    public async Task DescribesNumbersOnlyAsNumbers()
    {
        // The web defaults read numbers from strings, too, but responses always contain numbers.
        var schema = Generate(typeof(SampleFunctions))["components"]!["schemas"]!["SampleItem"]!;

        await Assert.That(schema["properties"]!["id"]!.ToJsonString()).IsEqualTo("""{"type":"integer"}""");
    }

    [Test]
    public async Task DescribesBearerSecurityForProtectedFunctions()
    {
        var document = OpenApiDocumentGenerator.Generate([typeof(SampleFunctions)], "Test API", "1.2.3", isAnonymous: _ => false);

        await Assert.That(document["paths"]![ItemPath]!["get"]!["security"]!.ToJsonString()).IsEqualTo("""[{"bearer":[]}]""");
        await Assert.That(document["components"]!["securitySchemes"]!["bearer"]!.ToJsonString())
            .IsEqualTo("""{"type":"http","scheme":"bearer","bearerFormat":"JWT"}""");
    }

    [Test]
    public async Task DescribesNoSecurityForAnonymousFunctions()
    {
        var document = OpenApiDocumentGenerator.Generate(
            [typeof(SampleFunctions)], "Test API", "1.2.3", isAnonymous: name => name == "GetItem");

        await Assert.That(document["paths"]![ItemPath]!["get"]!["security"]).IsNull();
    }

    [Test]
    public async Task DescribesNoSecurityWithoutAnAuthenticationRule()
    {
        var document = Generate(typeof(SampleFunctions));

        await Assert.That(document["paths"]![ItemPath]!["get"]!["security"]).IsNull();
        await Assert.That(document["components"]!["securitySchemes"]).IsNull();
    }

    [Test]
    public async Task IgnoresNonHttpFunctions()
    {
        var paths = Paths(Generate(typeof(SampleFunctions), typeof(NonHttpFunctions)));

        await Assert.That(paths).IsEquivalentTo([ItemPath]);
    }

    [Test]
    public async Task FailsWhenHttpMethodsAreMissing()
    {
        await Assert.That(() => Generate(typeof(AnyMethodFunction)))
            .Throws<InvalidOperationException>()
            .WithMessageContaining("AnyMethod");
    }

    [Test]
    public async Task FailsWhenRouteIsMissing()
    {
        await Assert.That(() => Generate(typeof(NoRouteFunction)))
            .Throws<InvalidOperationException>()
            .WithMessageContaining("NoRoute");
    }

    [Test]
    public async Task FailsWhenResponsesAreMissing()
    {
        await Assert.That(() => Generate(typeof(NoResponseFunction)))
            .Throws<InvalidOperationException>()
            .WithMessageContaining("NoResponse");
    }

    [Test]
    public async Task RendersInlineDocElementsInSummaries()
    {
        var operation = Generate(typeof(InlineDocFunction))["paths"]!["/inline-doc"]!["get"]!;

        await Assert.That(operation["summary"]!.GetValue<string>()).IsEqualTo("Returns a SampleItem for id, or null.");
    }

    [Test]
    public async Task FailsWhenSummaryIsMissing()
    {
        await Assert.That(() => Generate(typeof(NoSummaryFunction)))
            .Throws<InvalidOperationException>()
            .WithMessageContaining("NoSummary");
    }

    [Test]
    public async Task FailsWhenXmlDocumentationFileIsMissing()
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.xml");

        await Assert.That(() => XmlDocumentation.Load(path))
            .Throws<InvalidOperationException>()
            .WithMessageContaining($"XML documentation file not found at {path}");
    }

    [Test]
    public async Task FailsOnDuplicateSchemaNames()
    {
        await Assert.That(() => Generate(typeof(SampleFunctions), typeof(DuplicateNameFunction)))
            .Throws<InvalidOperationException>()
            .WithMessageContaining("SampleItem");
    }

    private static JsonObject Generate(params Type[] types) =>
        OpenApiDocumentGenerator.Generate(types, "Test API", "1.2.3");

    private static List<string> Paths(JsonObject document) =>
        document["paths"]!.AsObject().Select(path => path.Key).ToList();

    // Sample functions for the generator. They only carry attributes and doc comments and are never called.
    internal static class SampleFunctions
    {
        /// <summary>
        /// Gets an item.
        /// </summary>
        [Function("GetItem")]
        [ProducesResponseType<SampleItem>(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public static IActionResult GetItem(
            [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "items/{id:int}/{label?}")] HttpRequest request) =>
            new OkResult();

        public sealed record SampleItem(int Id, string Name, string? Note);
    }

    internal static class ListFunction
    {
        /// <summary>Gets items.</summary>
        [Function("List")]
        [ProducesResponseType<IReadOnlyList<SampleFunctions.SampleItem>>(StatusCodes.Status200OK)]
        public static IActionResult Run(
            [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "list")] HttpRequest request) =>
            new OkResult();
    }

    internal static class RepeatedTypeFunction
    {
        /// <summary>A type with two lists of the same type.</summary>
        [Function("RepeatedType")]
        [ProducesResponseType<SampleParent>(200)]
        public static IActionResult Run([HttpTrigger("get", Route = "repeated")] HttpRequest request) => new OkResult();

        public sealed record SampleParent(IReadOnlyList<SampleChild> First, IReadOnlyList<SampleChild> Second);

        public sealed record SampleChild(string Name);
    }

    internal static class ProblemFunction
    {
        /// <summary>Fails.</summary>
        [Function("Problem")]
        [ProducesResponseType<SampleProblem>(StatusCodes.Status502BadGateway)]
        public static IActionResult Run(
            [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "problem")] HttpRequest request) =>
            new OkResult();

        public sealed class SampleProblem : ProblemDetails;
    }

    internal static class NonHttpFunctions
    {
        [Function("NotHttp")]
        public static void NotHttp(string input)
        {
        }
    }

    internal static class TypedRouteFunction
    {
        /// <summary>Typed route parameters.</summary>
        [Function("Typed")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public static IActionResult Run(
            [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "typed/{a:int:min(1)}/{b:long}/{c:bool}/{d:guid}/{e:alpha?}")] HttpRequest request) =>
            new OkResult();
    }

    internal static class AnyMethodFunction
    {
        [Function("AnyMethod")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public static IActionResult Run(
            [HttpTrigger(AuthorizationLevel.Anonymous, Route = "any")] HttpRequest request) =>
            new OkResult();
    }

    internal static class QueryFunction
    {
        /// <summary>Has two query parameters.</summary>
        [Function("Query")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public static IActionResult Run(
            [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "query")] HttpRequest request, SampleQuery query) =>
            new OkResult();

        public sealed record SampleQuery(string First, string Second = "");
    }

    internal static class NoRouteFunction
    {
        [Function("NoRoute")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public static IActionResult Run(
            [HttpTrigger(AuthorizationLevel.Anonymous, "get")] HttpRequest request) =>
            new OkResult();
    }

    internal static class NoResponseFunction
    {
        [Function("NoResponse")]
        public static IActionResult Run(
            [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "no-response")] HttpRequest request) =>
            new OkResult();
    }

    internal static class InlineDocFunction
    {
        /// <summary>
        /// Returns a <see cref="SampleFunctions.SampleItem"/> for <c>id</c>, or <see langword="null"/>.
        /// </summary>
        [Function("InlineDoc")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public static IActionResult Run(
            [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "inline-doc")] HttpRequest request) =>
            new OkResult();
    }

    internal static class NoSummaryFunction
    {
        [Function("NoSummary")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public static IActionResult Run(
            [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "no-summary")] HttpRequest request) =>
            new OkResult();
    }

    internal static class DuplicateNameFunction
    {
        /// <summary>Returns a type with the same name as SampleFunctions.SampleItem.</summary>
        [Function("Duplicate")]
        [ProducesResponseType<SampleItem>(StatusCodes.Status200OK)]
        public static IActionResult Run(
            [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "duplicate")] HttpRequest request) =>
            new OkResult();

        public sealed record SampleItem(string Other);
    }
}
