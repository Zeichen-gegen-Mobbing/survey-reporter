using System.Text.Json.Serialization;

namespace SurveyReporter.Core.Bullying;

[JsonConverter(typeof(JsonStringEnumConverter<BullyingFeeling>))]
public enum BullyingFeeling
{
    Hurtful,
    RatherHurtful,
    Normal,
    RatherFun,
    Fun,
}
