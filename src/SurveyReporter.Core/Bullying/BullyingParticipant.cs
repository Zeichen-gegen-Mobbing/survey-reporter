namespace SurveyReporter.Core.Bullying;

public sealed record BullyingParticipant(IReadOnlyList<BullyingCriterion> MetCriteria, BullyingAnswers Answers);
