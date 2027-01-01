using System.Text.Json.Serialization;

namespace SurveyReporter.Core.LamaPoll;

/// <summary>A row of a matrix. Options and text fields have items too, but without a name.</summary>
internal sealed record QuestionItem
{
    [JsonConverter(typeof(ItemNameConverter))]
    public LocalizedText? Name { get; init; }
}
