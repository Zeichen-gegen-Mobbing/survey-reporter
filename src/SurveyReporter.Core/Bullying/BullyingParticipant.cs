namespace SurveyReporter.Core.Bullying;

/// <param name="MetCriteria">The result of the rules, so that the browser doesn't need them. A criterion can depend on the answers to two questions.</param>
/// <param name="Answers">The answers to show.</param>
public sealed record BullyingParticipant(IReadOnlyList<BullyingCriterion> MetCriteria, BullyingAnswers Answers);
