using System.Text.Json.Serialization;

namespace SurveyReporter.Core;

/// <summary>The five bullying criteria of issue #11.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<BullyingCriterion>))]
public enum BullyingCriterion
{
    /// <summary>Affected at least once a week.</summary>
    Frequency,

    /// <summary>For at least one month.</summary>
    Duration,

    /// <summary>By several persons, or by one who is superior in some way.</summary>
    PowerImbalance,

    /// <summary>Hurtful or rather hurtful.</summary>
    Harm,

    /// <summary>Feels helpless or can't stop it alone.</summary>
    Helplessness,
}

/// <summary>
/// The rules of the bullying criteria. A response that meets all of them counts as one bullying situation. A question
/// without an answer never meets a criterion.
/// </summary>
public static class BullyingCriteria
{
    public static bool IsMetBy(this BullyingCriterion criterion, BullyingAnswers answers) => criterion switch
    {
        BullyingCriterion.Frequency => answers.Frequency is BullyingFrequency.AtLeastOnceAWeek,
        BullyingCriterion.Duration => answers.Duration is BullyingDuration.AtLeastOneMonth or BullyingDuration.AtLeastThreeMonths,
        BullyingCriterion.PowerImbalance => answers.Persons is BullyingPersons.Several
            || answers.Characteristics.Any(characteristic => characteristic != PersonCharacteristic.None),
        BullyingCriterion.Harm => answers.Feeling is BullyingFeeling.Hurtful or BullyingFeeling.RatherHurtful,
        BullyingCriterion.Helplessness => answers.FeelsHelpless is true || answers.CanStopItAlone is false,
        _ => throw new ArgumentOutOfRangeException(nameof(criterion)),
    };

    /// <summary>Whether the survey has all questions of the criterion. Without one of them, the result could be wrong.</summary>
    public static bool HasQuestionsIn(this BullyingCriterion criterion, SurveyResponse response) => criterion switch
    {
        BullyingCriterion.Frequency => response.Frequency is not null,
        BullyingCriterion.Duration => response.Duration is not null,
        BullyingCriterion.PowerImbalance => response is
        {
            NumberOfPersons: not null,
            IsStronger: not null,
            IsOlder: not null,
            IsMorePopular: not null,
            IsSmarter: not null,
            IsSuperiorOtherwise: not null,
            HasNoCharacteristic: not null,
        },
        BullyingCriterion.Harm => response.Feeling is not null,
        BullyingCriterion.Helplessness => response is { FeelsHelpless: not null, CanStopItAlone: not null },
        _ => throw new ArgumentOutOfRangeException(nameof(criterion)),
    };
}
