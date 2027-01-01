using System.Text.Json.Serialization;

namespace SurveyReporter.Core.Bullying;

[JsonConverter(typeof(JsonStringEnumConverter<BullyingDuration>))]
public enum BullyingDuration
{
    LessThanOneMonth,
    AtLeastOneMonth,
    AtLeastThreeMonths,
}
