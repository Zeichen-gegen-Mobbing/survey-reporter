namespace SurveyReporter.Core;

public sealed record ParticipantAnswers(IReadOnlyList<BullyingCriterion> MetCriteria, BullyingAnswers Answers);
