using System.Text.Json.Serialization;

namespace SurveyReporter.Core.Bullying;

[JsonConverter(typeof(JsonStringEnumConverter<BullyingPersons>))]
public enum BullyingPersons
{
    One,
    Several,
}
