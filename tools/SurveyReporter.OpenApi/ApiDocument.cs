using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using SurveyReporter.Api;
using SurveyReporter.Api.Functions;

namespace SurveyReporter.OpenApi;

/// <summary>The OpenAPI description of SurveyReporter.Api.</summary>
public static class ApiDocument
{
    public const string Title = "Survey Reporter API";
    public const string Version = "0.1.0";

    private static readonly JsonSerializerOptions _writeOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        IndentSize = 2,
        NewLine = "\n",
    };

    public static JsonObject Generate() =>
        OpenApiDocumentGenerator.Generate(typeof(HealthFunction).Assembly.GetTypes(), Title, Version, ApiAuthentication.IsAnonymous);

    public static string ToJson(JsonNode document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return document.ToJsonString(_writeOptions) + "\n";
    }
}
