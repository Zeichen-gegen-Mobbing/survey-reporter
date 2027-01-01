using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;

namespace SurveyReporter.Core.LamaPoll;

/// <summary>A part of a question: options to choose from, or a text to write. Null is read like an empty list.</summary>
internal sealed record QuestionGroup
{
    /// <summary><c>SINGLELINE</c> or <c>MULTILINE</c> if the pupils write a text, otherwise <c>null</c>.</summary>
    public string? InputType { get; init; }

    /// <summary>The columns of the answers: one, one per option (multiple choice) or one per row (matrix).</summary>
    [JsonPropertyName("varnames")]
    [AllowNull]
    public IReadOnlyList<string> Variables { get; init => field = value ?? []; } = [];

    /// <summary>The value of each option.</summary>
    [AllowNull]
    public IReadOnlyList<string> Codes { get; init => field = value ?? []; } = [];

    /// <summary>The text of each option.</summary>
    [AllowNull]
    public IReadOnlyList<LocalizedText> Labels { get; init => field = value ?? []; } = [];

    /// <summary>The rows of a matrix.</summary>
    [AllowNull]
    public IReadOnlyList<QuestionItem> Items { get; init => field = value ?? []; } = [];
}
