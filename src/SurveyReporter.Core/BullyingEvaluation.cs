namespace SurveyReporter.Core;

/// <summary>How the bullying criteria apply to a class.</summary>
/// <param name="FinishedResponses">The number of finished responses, including those not in <paramref name="Participants"/>.</param>
/// <param name="Situations">The number of responses that meet all five criteria.</param>
/// <param name="Participants">Only those who meet at least one criterion.</param>
public sealed record BullyingEvaluation(
    int FinishedResponses,
    int Situations,
    IReadOnlyList<ParticipantAnswers> Participants);

public sealed record ParticipantAnswers(IReadOnlyList<BullyingCriterion> MetCriteria, BullyingAnswers Answers);
