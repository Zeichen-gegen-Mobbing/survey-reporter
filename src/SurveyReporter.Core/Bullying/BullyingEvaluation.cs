namespace SurveyReporter.Core.Bullying;

/// <summary>How the bullying criteria apply to a class.</summary>
/// <param name="Situations">The number of responses that meet all five criteria.</param>
/// <param name="Participants">Only those who meet at least one criterion.</param>
public sealed record BullyingEvaluation(
    int Situations,
    IReadOnlyList<BullyingParticipant> Participants);
