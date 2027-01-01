using System.Text.Json;
using System.Text.Json.Serialization;

namespace SurveyReporter.Core.LamaPoll;

/// <summary>LamaPoll sends an empty array instead of a name that an item doesn't have.</summary>
internal sealed class ItemNameConverter : JsonConverter<LocalizedText>
{
    public override LocalizedText? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartArray)
        {
            return JsonSerializer.Deserialize<LocalizedText>(ref reader, options);
        }

        return reader.Read() && reader.TokenType == JsonTokenType.EndArray ? null : throw new JsonException();
    }

    public override void Write(Utf8JsonWriter writer, LocalizedText value, JsonSerializerOptions options) => throw new NotSupportedException();
}
