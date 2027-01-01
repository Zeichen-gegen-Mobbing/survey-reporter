using SurveyReporter.Core.Bullying;
using SurveyReporter.Core.Questions;

namespace SurveyReporter.Core;

/// <summary>The answers of one participant who finished the survey. Never log them (NFR-22).</summary>
/// <param name="School">The school's key, e.g. <c>schule-a</c>. Can be empty, like grade and class.</param>
/// <param name="Grade">The grade, e.g. <c>7</c>.</param>
/// <param name="Class">The class within the grade, e.g. <c>a</c>.</param>
/// <param name="Frequency">How often the pupil is affected. <c>null</c> without an answer, like the following.</param>
/// <param name="Duration">Since when.</param>
/// <param name="Persons">How many persons do it.</param>
/// <param name="Characteristics">What applies to the one person. Empty without an answer.</param>
/// <param name="Feeling">How the pupil feels about it.</param>
/// <param name="FeelsHelpless">The pupil feels helpless.</param>
/// <param name="CanStopItAlone">The pupil believes to be able to stop it alone.</param>
/// <param name="Answers">The answers to all questions for the report, including the bullying questions.</param>
public sealed record ParticipantAnswers(
    string School,
    string Grade,
    string Class,
    BullyingFrequency? Frequency,
    BullyingDuration? Duration,
    BullyingPersons? Persons,
    IReadOnlyList<PersonCharacteristic> Characteristics,
    BullyingFeeling? Feeling,
    bool? FeelsHelpless,
    bool? CanStopItAlone,
    IReadOnlyList<Answer> Answers);
