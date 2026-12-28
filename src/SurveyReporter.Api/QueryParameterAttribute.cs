namespace SurveyReporter.Api;

/// <summary>Names an optional query parameter of an HTTP function for the OpenAPI description.</summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public sealed class QueryParameterAttribute(string name) : Attribute
{
    public string Name { get; } = name;
}
