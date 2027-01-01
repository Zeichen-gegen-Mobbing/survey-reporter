namespace SurveyReporter.Core.LamaPoll;

/// <summary>A text of the question catalog, e.g. <c>{"de": "…"}</c>.</summary>
internal sealed record LocalizedText
{
    public required string De { get; init; }
}
