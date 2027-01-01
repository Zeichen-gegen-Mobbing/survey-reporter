namespace SurveyReporter.Core.Questions;

/// <param name="Question">The <see cref="MatrixQuestion"/>.</param>
/// <param name="Rows">Only the answered rows.</param>
public sealed record MatrixAnswer(QuestionInformation Question, IReadOnlyList<ChoiceAnswer> Rows)
    : Answer(Question);
