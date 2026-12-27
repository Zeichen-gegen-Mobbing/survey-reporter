namespace SurveyReporter.Core;

/// <summary>A school class as LamaPoll knows it. Every key can be empty. Never log it.</summary>
public sealed record SchoolClass(string School, string Grade, string Class);

/// <summary>The answers of a class to the bullying questions.</summary>
/// <param name="FinishedResponses">The number of finished responses, including those not in <paramref name="Participants"/>.</param>
/// <param name="Situations">The number of responses that meet all five criteria. <c>null</c> if a criterion can't be checked.</param>
/// <param name="UncheckedCriteria">The criteria that can't be checked, because the survey lacks one of their questions.</param>
/// <param name="Participants">Only those who meet at least one criterion.</param>
public sealed record ClassAnswers(
    int FinishedResponses,
    int? Situations,
    IReadOnlyList<BullyingCriterion> UncheckedCriteria,
    IReadOnlyList<ParticipantAnswers> Participants);

public sealed record ParticipantAnswers(IReadOnlyList<BullyingCriterion> MetCriteria, BullyingAnswers Answers);
