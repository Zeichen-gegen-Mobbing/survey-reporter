using System.Text.Json.Serialization;

namespace SurveyReporter.Core.Bullying;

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
