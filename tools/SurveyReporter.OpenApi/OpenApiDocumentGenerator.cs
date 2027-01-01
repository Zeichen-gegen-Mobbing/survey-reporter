using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Azure.Functions.Worker;

namespace SurveyReporter.OpenApi;

/// <summary>
/// Builds an OpenAPI 3.1 document from Azure Functions HTTP triggers.
/// Routes and methods come from <see cref="HttpTriggerAttribute"/>, responses from
/// <see cref="ProducesResponseTypeAttribute"/>, query parameters from the type of the parameter named "query",
/// summaries from the &lt;summary&gt; doc comment of the function
/// and schemas from <see cref="JsonSchemaExporter"/> with the serializer settings of the API (web defaults).
/// </summary>
public static partial class OpenApiDocumentGenerator
{
    private const string SchemaReferencePrefix = "#/components/schemas/";
    private const string BearerScheme = "bearer";

    // The web defaults also read numbers from strings, but only responses are described and they contain numbers.
    private static readonly JsonSerializerOptions _responseOptions =
        new(JsonSerializerOptions.Web) { NumberHandling = JsonNumberHandling.Strict };

    private static readonly JsonSchemaExporterOptions _schemaOptions = new() { TreatNullObliviousAsNonNullable = true };

    /// <param name="types">Types whose HTTP functions are described.</param>
    /// <param name="title">Document title.</param>
    /// <param name="version">Document version.</param>
    /// <param name="isAnonymous">Tells by function name which functions need no token. Without it, no security is described.</param>
    public static JsonObject Generate(IEnumerable<Type> types, string title, string version, Func<string, bool>? isAnonymous = null)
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

                var operation = Operation(name, method, httpMethod, route, schemas);
                if (isAnonymous is not null && !isAnonymous(name))
                {
                    operation["security"] = new JsonArray(new JsonObject { [BearerScheme] = new JsonArray() });
                }

                pathItem[httpMethod] = operation;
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
            ["components"] = Components(schemasNode, isAnonymous is not null),
        };
    }

    private static JsonObject Components(JsonObject schemas, bool describeSecurity)
    {
        var components = new JsonObject { ["schemas"] = schemas };
        if (describeSecurity)
        {
            components["securitySchemes"] = new JsonObject
            {
                [BearerScheme] = new JsonObject { ["type"] = "http", ["scheme"] = "bearer", ["bearerFormat"] = "JWT" },
            };
        }

        return components;
    }

    private static JsonObject Operation(
        string name,
        MethodInfo method,
        string httpMethod,
        string route,
        SortedDictionary<string, (Type Type, JsonNode Schema)> schemas)
    {
        var operation = new JsonObject { ["operationId"] = OperationId(name, httpMethod) };

        var summary = XmlDocumentation.Summary(method);
        if (summary is not null)
        {
            operation["summary"] = summary;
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

        // The Functions worker binds the query string to the parameter with this name.
        if (method.GetParameters().FirstOrDefault(parameter => parameter.Name == "query") is { } query)
        {
            var schema = _responseOptions.GetJsonSchemaAsNode(query.ParameterType, _schemaOptions);
            var required = schema["required"]?.AsArray().Select(property => property!.GetValue<string>()).ToHashSet() ?? [];
            foreach (var (property, propertySchema) in schema["properties"]!.AsObject())
            {
                parameters.Add(new JsonObject
                {
                    ["name"] = property,
                    ["in"] = "query",
                    ["required"] = required.Contains(property),
                    ["schema"] = propertySchema!.DeepClone(),
                });
            }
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
                var mediaType = type.IsAssignableTo(typeof(ProblemDetails)) ? "application/problem+json" : "application/json";
                responseNode["content"] = new JsonObject
                {
                    [mediaType] = new JsonObject
                    {
                        ["schema"] = Schema(type, schemas),
                    },
                };
            }

            responses[response.StatusCode.ToString(System.Globalization.CultureInfo.InvariantCulture)] = responseNode;
        }

        operation["responses"] = responses;

        if (summary is null)
        {
            throw new InvalidOperationException($"Function '{name}' needs a /// <summary> doc comment.");
        }

        return operation;
    }

    /// <summary>A reference to the type's schema, or an array of such references for an <see cref="IReadOnlyList{T}"/>.</summary>
    private static JsonObject Schema(Type type, SortedDictionary<string, (Type Type, JsonNode Schema)> schemas) =>
        type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyList<>)
            ? new JsonObject { ["type"] = "array", ["items"] = Schema(type.GetGenericArguments()[0], schemas) }
            : new JsonObject { ["$ref"] = SchemaReferencePrefix + Register(type, schemas) };

    private static string Register(Type type, SortedDictionary<string, (Type Type, JsonNode Schema)> schemas)
    {
        if (schemas.TryGetValue(type.Name, out var existing))
        {
            return existing.Type == type
                ? type.Name
                : throw new InvalidOperationException(
                    $"Schema name '{type.Name}' is used by '{existing.Type.FullName}' and '{type.FullName}'. Rename one of the types.");
        }

        var schema = _responseOptions.GetJsonSchemaAsNode(type, _schemaOptions);
        InlineReferences(schema, schema);
        schemas[type.Name] = (type, schema);
        return type.Name;
    }

    /// <summary>
    /// Replaces the references with which the exporter describes a type that occurs again in a schema, e.g.
    /// <c>#/properties/a/items</c>. openapi-typescript can't resolve such paths. Recursive types aren't supported.
    /// </summary>
    private static void InlineReferences(JsonNode? node, JsonNode root)
    {
        if (node is JsonObject schema && schema["$ref"] is JsonValue reference)
        {
            var target = reference.GetValue<string>().Split('/').Skip(1).Aggregate(root, (parent, name) => parent[name]!);
            schema.ReplaceWith(target.DeepClone());
            return;
        }

        IEnumerable<JsonNode?> children = node switch
        {
            JsonObject parent => parent.Select(property => property.Value),
            JsonArray parent => parent,
            _ => [],
        };
        foreach (var child in children.ToList())
        {
            InlineReferences(child, root);
        }
    }

    /// <summary>"Health" + GET gives "getHealth"; "GetItem" + GET gives "getItem".</summary>
    private static string OperationId(string functionName, string httpMethod) =>
        functionName.StartsWith(httpMethod, StringComparison.OrdinalIgnoreCase)
            ? char.ToLowerInvariant(functionName[0]) + functionName[1..]
            : httpMethod + functionName;

    private static IEnumerable<(string Name, MethodInfo Method, HttpTriggerAttribute Trigger)> HttpFunctions(IEnumerable<Type> types) =>
        from type in types
        from method in type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly)
        let function = method.GetCustomAttribute<FunctionAttribute>()
        where function is not null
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
