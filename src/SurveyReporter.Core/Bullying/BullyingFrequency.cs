using System.Text.Json.Serialization;

namespace SurveyReporter.Core.Bullying;

[JsonConverter(typeof(JsonStringEnumConverter<BullyingFrequency>))]
public enum BullyingFrequency
{
    AtLeastOnceAWeek,
    LessThanOnceAWeek,
}
