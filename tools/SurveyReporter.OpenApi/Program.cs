using SurveyReporter.OpenApi;

// Writes the OpenAPI description of the API to the given file (default: src/SurveyReporter.Api/openapi.json).
var output = args.Length > 0 ? args[0] : Path.Combine("src", "SurveyReporter.Api", "openapi.json");

File.WriteAllText(output, ApiDocument.ToJson(ApiDocument.Generate()));
Console.WriteLine($"Wrote {output}");
