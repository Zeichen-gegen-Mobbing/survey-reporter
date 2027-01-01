namespace SurveyReporter.Core.Questions;

/// <param name="Question">The <see cref="ChoiceQuestion"/>.</param>
/// <param name="Options">The chosen options.</param>
/// <param name="Texts">One per text field, e.g. of an option "andere:", empty if the pupil wrote none into it.</param>
public sealed record ChoiceAnswer(QuestionInformation Question, IReadOnlyList<AnswerOption> Options, IReadOnlyList<string> Texts)
    : Answer(Question);
