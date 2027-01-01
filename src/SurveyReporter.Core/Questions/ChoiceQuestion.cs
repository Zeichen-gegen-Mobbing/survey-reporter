namespace SurveyReporter.Core.Questions;

/// <summary>A question with options to choose from.</summary>
public abstract record ChoiceQuestion(string Key, string Text, IReadOnlyList<AnswerOption> Options)
    : QuestionInformation(Key, Text);
