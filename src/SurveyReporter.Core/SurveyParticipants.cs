namespace SurveyReporter.Core;

/// <summary>Everyone who took part in the survey.</summary>
/// <param name="Finished">The answers of everyone who finished the survey.</param>
/// <param name="Unfinished">The class of everyone who didn't, without any answers. One entry per participant.</param>
public sealed record SurveyParticipants(IReadOnlyList<ParticipantAnswers> Finished, IReadOnlyList<SchoolClass> Unfinished);
