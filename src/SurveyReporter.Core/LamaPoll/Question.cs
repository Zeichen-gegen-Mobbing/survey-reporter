using System.Text.Json;
using System.Text.Json.Serialization;

namespace SurveyReporter.Core.LamaPoll;

/// <summary>A question of LamaPoll's question catalog.</summary>
internal sealed record Question
{
    public int PagePosition { get; init; }

    /// <summary>The position on the page.</summary>
    public int Position { get; init; }

    /// <summary>LamaPoll documents a text per language, e.g. <c>{"de": "…"}</c>.</summary>
    [JsonPropertyName("question")]
    public JsonElement Text { get; init; }

    /// <summary>E.g. <c>CHOICE</c>, <c>MATRIX</c> or <c>INPUT</c>.</summary>
    public string? Type { get; init; }

    /// <summary>Together they hold all answers to the question, e.g. the options and the text for "andere:".</summary>
    public IReadOnlyList<QuestionGroup> Groups { get; init; } = [];
}
