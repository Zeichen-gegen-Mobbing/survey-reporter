using System.Text.Json.Serialization;

namespace SurveyReporter.Core.Bullying;

[JsonConverter(typeof(JsonStringEnumConverter<PersonCharacteristic>))]
public enum PersonCharacteristic
{
    Stronger,
    Older,
    MorePopular,
    Smarter,
    Other,

    /// <summary>The pupil chose "none of these".</summary>
    None,
}
