using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Azure.Functions.Worker;

namespace SurveyReporter.OpenApi;

/// <summary>
/// Builds an OpenAPI 3.1 document from Azure Functions HTTP triggers.
/// Routes and methods come from <see cref="HttpTriggerAttribute"/>, responses from
/// <see cref="ProducesResponseTypeAttribute"/>, summaries from <see cref="EndpointSummaryAttribute"/>
/// and schemas from <see cref="JsonSchemaExporter"/> with the serializer settings of the API (web defaults).
/// Functions marked with <c>[ApiExplorerSettings(IgnoreApi = true)]</c> are left out.
/// </summary>
public static partial class OpenApiDocumentGenerator
{
    private const string SchemaReferencePrefix = "#/components/schemas/";

    private static readonly JsonSchemaExporterOptions _schemaOptions = new() { TreatNullObliviousAsNonNullable = true };

    public static JsonObject Generate(IEnumerable<Type> types, string title, string version)
    {
        ArgumentNullException.ThrowIfNull(types);

        var paths = new SortedDictionary<string, JsonObject>(StringComparer.Ordinal);
        var schemas = new SortedDictionary<string, (Type Type, JsonNode Schema)>(StringComparer.Ordinal);

        foreach (var (name, method, trigger) in HttpFunctions(types))
        {
            var route = trigger.Route ?? throw new InvalidOperationException(
                $"Function '{name}' needs an explicit Route in its HttpTrigger.");
            var httpMethods = trigger.Methods is { Length: > 0 } methods
                ? methods
                : throw new InvalidOperationException($"Function '{name}' must list its HTTP methods in its HttpTrigger.");

            var path = "/" + RouteParameter().Replace(route, match => $"{{{match.Groups["name"].Value}}}");
            var pathItem = paths.TryGetValue(path, out var existing) ? existing : paths[path] = [];

            foreach (var httpMethod in httpMethods.Select(m => m.ToLowerInvariant()))
            {
                if (pathItem.ContainsKey(httpMethod))
                {
                    throw new InvalidOperationException($"Operation '{httpMethod.ToUpperInvariant()} {path}' is defined twice.");
                }

                pathItem[httpMethod] = Operation(name, method, httpMethod, route, schemas);
            }
        }

        var pathsNode = new JsonObject();
        foreach (var (path, item) in paths)
        {
            pathsNode[path] = item;
        }

        var schemasNode = new JsonObject();
        foreach (var (name, (_, schema)) in schemas)
        {
            schemasNode[name] = schema;
        }

        return new JsonObject
        {
            ["openapi"] = "3.1.0",
            ["info"] = new JsonObject { ["title"] = title, ["version"] = version },
            ["servers"] = new JsonArray(new JsonObject { ["url"] = "/api" }),
            ["paths"] = pathsNode,
            ["components"] = new JsonObject { ["schemas"] = schemasNode },
        };
    }

    private static JsonObject Operation(
        string name,
        MethodInfo method,
        string httpMethod,
        string route,
        SortedDictionary<string, (Type Type, JsonNode Schema)> schemas)
    {
        var operation = new JsonObject { ["operationId"] = OperationId(name, httpMethod) };

        if (method.GetCustomAttribute<EndpointSummaryAttribute>() is { } summary)
        {
            operation["summary"] = summary.Summary;
        }

        var parameters = new JsonArray();
        foreach (Match match in RouteParameter().Matches(route))
        {
            parameters.Add(new JsonObject
            {
                ["name"] = match.Groups["name"].Value,
                ["in"] = "path",
                ["required"] = true,
                ["schema"] = PathParameterSchema(match.Groups["constraints"].Value),
            });
        }

        if (parameters.Count > 0)
        {
            operation["parameters"] = parameters;
        }

        var produces = method.GetCustomAttributes<ProducesResponseTypeAttribute>().OrderBy(p => p.StatusCode).ToList();
        if (produces.Count == 0)
        {
            throw new InvalidOperationException($"Function '{name}' needs at least one [ProducesResponseType].");
        }

        var responses = new JsonObject();
        foreach (var response in produces)
        {
            var description = ReasonPhrases.GetReasonPhrase(response.StatusCode);
            var responseNode = new JsonObject { ["description"] = description.Length > 0 ? description : "Response" };
            if (response.Type is { } type && type != typeof(void))
            {
                responseNode["content"] = new JsonObject
                {
                    ["application/json"] = new JsonObject
                    {
                        ["schema"] = new JsonObject { ["$ref"] = SchemaReferencePrefix + Register(type, schemas) },
                    },
                };
            }

            responses[response.StatusCode.ToString(System.Globalization.CultureInfo.InvariantCulture)] = responseNode;
        }

        operation["responses"] = responses;
        return operation;
    }

    private static string Register(Type type, SortedDictionary<string, (Type Type, JsonNode Schema)> schemas)
    {
        if (schemas.TryGetValue(type.Name, out var existing))
        {
            return existing.Type == type
                ? type.Name
                : throw new InvalidOperationException(
                    $"Schema name '{type.Name}' is used by '{existing.Type.FullName}' and '{type.FullName}'. Rename one of the types.");
        }

        schemas[type.Name] = (type, JsonSerializerOptions.Web.GetJsonSchemaAsNode(type, _schemaOptions));
        return type.Name;
    }

    /// <summary>"Hello" + GET gives "getHello"; "GetItem" + GET gives "getItem".</summary>
    private static string OperationId(string functionName, string httpMethod) =>
        functionName.StartsWith(httpMethod, StringComparison.OrdinalIgnoreCase)
            ? char.ToLowerInvariant(functionName[0]) + functionName[1..]
            : httpMethod + functionName;

    private static IEnumerable<(string Name, MethodInfo Method, HttpTriggerAttribute Trigger)> HttpFunctions(IEnumerable<Type> types) =>
        from type in types
        from method in type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly)
        let function = method.GetCustomAttribute<FunctionAttribute>()
        where function is not null
        where method.GetCustomAttribute<ApiExplorerSettingsAttribute>()?.IgnoreApi != true
        let trigger = method.GetParameters()
            .Select(parameter => parameter.GetCustomAttribute<HttpTriggerAttribute>())
            .FirstOrDefault(attribute => attribute is not null)
        where trigger is not null
        orderby function.Name
        select (function.Name, method, trigger);

    /// <summary>
    /// Schema for a path parameter from its route constraints, e.g. ":int:min(1)".
    /// int, long, bool and guid give typed schemas; everything else is a string.
    /// </summary>
    private static JsonObject PathParameterSchema(string constraints)
    {
        foreach (var constraint in constraints.Split(':', StringSplitOptions.RemoveEmptyEntries))
        {
            var name = constraint.TrimEnd('?').Split('=')[0].Split('(')[0];
            switch (name.ToLowerInvariant())
            {
                case "int":
                    return new JsonObject { ["type"] = "integer", ["format"] = "int32" };
                case "long":
                    return new JsonObject { ["type"] = "integer", ["format"] = "int64" };
                case "bool":
                    return new JsonObject { ["type"] = "boolean" };
                case "guid":
                    return new JsonObject { ["type"] = "string", ["format"] = "uuid" };
                default:
                    break;
            }
        }

        return new JsonObject { ["type"] = "string" };
    }

    /// <summary>A route parameter like {id}, {id:int}, {label?}, {*rest} or {page=1}.</summary>
    [GeneratedRegex(@"\{\**(?<name>[A-Za-z_][A-Za-z0-9_]*)(?<constraints>[^}]*)\}")]
    private static partial Regex RouteParameter();
}
