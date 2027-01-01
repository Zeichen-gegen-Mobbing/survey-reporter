namespace SurveyReporter.Core.Bullying;

/// <summary>Evaluates the bullying criteria of issue #11.</summary>
public sealed class BullyingService(SurveyService survey)
{
    public async Task<BullyingEvaluation> EvaluateAsync(SchoolClass schoolClass, CancellationToken cancellationToken = default)
    {
        var criteria = Enum.GetValues<BullyingCriterion>();
        var participants = (await survey.GetParticipantsAsync(schoolClass, cancellationToken))
            .Select(participant => new BullyingParticipant(
                [.. criteria.Where(criterion => IsMet(criterion, participant))],
                new BullyingAnswers(
                    participant.Frequency,
                    participant.Duration,
                    participant.Persons,
                    participant.Characteristics,
                    participant.Feeling,
                    participant.FeelsHelpless,
                    participant.CanStopItAlone)))
            .Where(participant => participant.MetCriteria.Count > 0)
            .ToList();

        return new BullyingEvaluation(
            participants.Count(participant => participant.MetCriteria.Count == criteria.Length),
            participants);
    }

    /// <summary>A question without an answer never meets a criterion.</summary>
    private static bool IsMet(BullyingCriterion criterion, ParticipantAnswers answers) => criterion switch
    {
        BullyingCriterion.Frequency => answers.Frequency is BullyingFrequency.AtLeastOnceAWeek,
        BullyingCriterion.Duration => answers.Duration is BullyingDuration.AtLeastOneMonth or BullyingDuration.AtLeastThreeMonths,
        BullyingCriterion.PowerImbalance => answers.Persons is BullyingPersons.Several
            || answers.Characteristics.Any(characteristic => characteristic != PersonCharacteristic.None),
        BullyingCriterion.Harm => answers.Feeling is BullyingFeeling.Hurtful or BullyingFeeling.RatherHurtful,
        BullyingCriterion.Helplessness => answers.FeelsHelpless is true || answers.CanStopItAlone is false,
        _ => throw new ArgumentOutOfRangeException(nameof(criterion)),
    };
}
