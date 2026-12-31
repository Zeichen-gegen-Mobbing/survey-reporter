namespace SurveyReporter.Core.Bullying;

/// <summary>The answers of one participant to the bullying questions, without school and class. <c>null</c> means no answer.</summary>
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
    bool? CanStopItAlone);
