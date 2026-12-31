namespace SurveyReporter.Core;

/// <param name="Question">The <see cref="ChoiceQuestion"/>.</param>
/// <param name="Options">The chosen options.</param>
/// <param name="Texts">The text for an option such as "andere:".</param>
public sealed record ChoiceAnswer(QuestionInformation Question, IReadOnlyList<AnswerOption> Options, IReadOnlyList<string> Texts)
    : Answer(Question);
