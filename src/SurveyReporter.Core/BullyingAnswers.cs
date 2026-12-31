using System.Text.Json.Serialization;
using SurveyReporter.Core.LamaPoll;

namespace SurveyReporter.Core;

/// <summary>
/// The answers of one response to the bullying questions. The codes come from issue #11. Anything else, such as a
/// question without an answer, is <c>null</c>.
/// </summary>
/// <param name="Frequency">How often the pupil is affected.</param>
/// <param name="Duration">Since when.</param>
/// <param name="Persons">How many persons do it.</param>
/// <param name="Characteristics">What applies to the one person. Empty without an answer.</param>
/// <param name="Feeling">How the pupil feels about it.</param>
/// <param name="FeelsHelpless">The pupil feels helpless.</param>
/// <param name="CanStopItAlone">The pupil believes to be able to stop it alone.</param>
public sealed record BullyingAnswers(
    BullyingFrequency? Frequency,
    BullyingDuration? Duration,
    BullyingPersons? Persons,
    IReadOnlyList<PersonCharacteristic> Characteristics,
    BullyingFeeling? Feeling,
    bool? FeelsHelpless,
    bool? CanStopItAlone)
{
    public static BullyingAnswers Of(SurveyResponse response) => new(
        Frequency: response.Frequency switch
        {
            "1" => BullyingFrequency.AtLeastOnceAWeek,
            "2" => BullyingFrequency.LessThanOnceAWeek,
            _ => null,
        },
        Duration: response.Duration switch
        {
            "1" => BullyingDuration.LessThanOneMonth,
            "2" => BullyingDuration.AtLeastOneMonth,
            "3" => BullyingDuration.AtLeastThreeMonths,
            _ => null,
        },
        Persons: response.NumberOfPersons switch
        {
            "1" => BullyingPersons.One,
            "2" => BullyingPersons.Several,
            _ => null,
        },
        Characteristics:
        [
            .. new (string? Code, PersonCharacteristic Characteristic)[]
            {
                (response.IsStronger, PersonCharacteristic.Stronger),
                (response.IsOlder, PersonCharacteristic.Older),
                (response.IsMorePopular, PersonCharacteristic.MorePopular),
                (response.IsSmarter, PersonCharacteristic.Smarter),
                (response.IsSuperiorOtherwise, PersonCharacteristic.Other),
                (response.HasNoCharacteristic, PersonCharacteristic.None),
            }
            .Where(option => option.Code == "1")
            .Select(option => option.Characteristic),
        ],
        Feeling: response.Feeling switch
        {
            "1" => BullyingFeeling.Hurtful,
            "2" => BullyingFeeling.RatherHurtful,
            "3" => BullyingFeeling.Normal,
            "4" => BullyingFeeling.RatherFun,
            "5" => BullyingFeeling.Fun,
            _ => null,
        },
        FeelsHelpless: YesOrNo(response.FeelsHelpless),
        CanStopItAlone: YesOrNo(response.CanStopItAlone));

    /// <summary>
    /// The answer to a yes/no question: LamaPoll's code <c>1</c> is yes and <c>2</c> is no. Anything else, such as no
    /// answer, is <c>null</c>.
    /// </summary>
    private static bool? YesOrNo(string code) => code switch
    {
        "1" => true,
        "2" => false,
        _ => null,
    };
}

[JsonConverter(typeof(JsonStringEnumConverter<BullyingFrequency>))]
public enum BullyingFrequency
{
    AtLeastOnceAWeek,
    LessThanOnceAWeek,
}

[JsonConverter(typeof(JsonStringEnumConverter<BullyingDuration>))]
public enum BullyingDuration
{
    LessThanOneMonth,
    AtLeastOneMonth,
    AtLeastThreeMonths,
}

[JsonConverter(typeof(JsonStringEnumConverter<BullyingPersons>))]
public enum BullyingPersons
{
    One,
    Several,
}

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

[JsonConverter(typeof(JsonStringEnumConverter<BullyingFeeling>))]
public enum BullyingFeeling
{
    Hurtful,
    RatherHurtful,
    Normal,
    RatherFun,
    Fun,
}
