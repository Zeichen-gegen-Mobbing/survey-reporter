namespace SurveyReporter.Core.Questions;

/// <param name="Question">The <see cref="FreeTextQuestion"/>.</param>
/// <param name="Texts">One per text field, empty if the pupil wrote none into it.</param>
public sealed record FreeTextAnswer(QuestionInformation Question, IReadOnlyList<string> Texts)
    : Answer(Question);
